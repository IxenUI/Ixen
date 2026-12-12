#include "file_chooser.h"
#include "../window/native_window.h"

#include <dbus/dbus.h>

#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#define PORTAL_NAME "org.freedesktop.portal.Desktop"
#define PORTAL_PATH "/org/freedesktop/portal/desktop"
#define FILE_CHOOSER "org.freedesktop.portal.FileChooser"
#define REQUEST "org.freedesktop.portal.Request"
#define REQUEST_ROOT "/org/freedesktop/portal/desktop/request/"
#define CALL_TIMEOUT 10000

#define PICKED 1
#define CANCELLED 0
#define FAILED -1

static unsigned int _requests = 0;

typedef struct Text
{
    char* data;
    size_t length;
    size_t capacity;
} Text;

static int Append(Text* text, const char* data, size_t length)
{
    if (text->length + length + 1 > text->capacity)
    {
        size_t capacity = text->capacity == 0 ? 256 : text->capacity;

        while (text->length + length + 1 > capacity)
        {
            capacity *= 2;
        }

        char* grown = realloc(text->data, capacity);

        if (grown == NULL)
        {
            return 0;
        }

        text->data = grown;
        text->capacity = capacity;
    }

    memcpy(text->data + text->length, data, length);
    text->length += length;
    text->data[text->length] = '\0';

    return 1;
}

static int HexValue(char character)
{
    if (character >= '0' && character <= '9')
    {
        return character - '0';
    }

    if (character >= 'a' && character <= 'f')
    {
        return character - 'a' + 10;
    }

    if (character >= 'A' && character <= 'F')
    {
        return character - 'A' + 10;
    }

    return -1;
}

static void AppendLocation(Text* text, const char* uri)
{
    if (uri == NULL || uri[0] == '\0')
    {
        return;
    }

    if (text->length > 0)
    {
        Append(text, "\n", 1);
    }

    if (strncmp(uri, "file://", 7) != 0)
    {
        Append(text, uri, strlen(uri));
        return;
    }

    const char* path = uri + 7;

    if (path[0] != '/')
    {
        path = strchr(path, '/');

        if (path == NULL)
        {
            return;
        }
    }

    for (const char* at = path; *at != '\0'; at++)
    {
        if (at[0] == '%' && HexValue(at[1]) >= 0 && HexValue(at[2]) >= 0)
        {
            char decoded = (char)(HexValue(at[1]) * 16 + HexValue(at[2]));

            Append(text, &decoded, 1);
            at += 2;
            continue;
        }

        Append(text, at, 1);
    }
}

static void OpenEntry(DBusMessageIter* dict, const char* key, const char* signature,
    DBusMessageIter* entry, DBusMessageIter* variant)
{
    dbus_message_iter_open_container(dict, DBUS_TYPE_DICT_ENTRY, NULL, entry);
    dbus_message_iter_append_basic(entry, DBUS_TYPE_STRING, &key);
    dbus_message_iter_open_container(entry, DBUS_TYPE_VARIANT, signature, variant);
}

static void CloseEntry(DBusMessageIter* dict, DBusMessageIter* entry, DBusMessageIter* variant)
{
    dbus_message_iter_close_container(entry, variant);
    dbus_message_iter_close_container(dict, entry);
}

static void AppendString(DBusMessageIter* dict, const char* key, const char* value)
{
    DBusMessageIter entry;
    DBusMessageIter variant;

    OpenEntry(dict, key, "s", &entry, &variant);
    dbus_message_iter_append_basic(&variant, DBUS_TYPE_STRING, &value);
    CloseEntry(dict, &entry, &variant);
}

static void AppendBoolean(DBusMessageIter* dict, const char* key, int value)
{
    DBusMessageIter entry;
    DBusMessageIter variant;
    dbus_bool_t flag = value ? TRUE : FALSE;

    OpenEntry(dict, key, "b", &entry, &variant);
    dbus_message_iter_append_basic(&variant, DBUS_TYPE_BOOLEAN, &flag);
    CloseEntry(dict, &entry, &variant);
}

static void AppendBytes(DBusMessageIter* dict, const char* key, const char* value)
{
    DBusMessageIter entry;
    DBusMessageIter variant;
    DBusMessageIter bytes;
    int length = (int)strlen(value) + 1;

    OpenEntry(dict, key, "ay", &entry, &variant);
    dbus_message_iter_open_container(&variant, DBUS_TYPE_ARRAY, "y", &bytes);
    dbus_message_iter_append_fixed_array(&bytes, DBUS_TYPE_BYTE, &value, length);
    dbus_message_iter_close_container(&variant, &bytes);
    CloseEntry(dict, &entry, &variant);
}

static void IgnoringCase(const char* pattern, char* glob, size_t size)
{
    size_t used = 0;

    for (const char* at = pattern; *at != '\0' && used + 5 < size; at++)
    {
        unsigned char character = (unsigned char)*at;

        if (isalpha(character))
        {
            glob[used++] = '[';
            glob[used++] = (char)tolower(character);
            glob[used++] = (char)toupper(character);
            glob[used++] = ']';
            continue;
        }

        glob[used++] = (char)character;
    }

    glob[used] = '\0';
}

static void AppendFilters(DBusMessageIter* dict, const char* filters)
{
    if (filters == NULL || filters[0] == '\0')
    {
        return;
    }

    char* copy = strdup(filters);

    if (copy == NULL)
    {
        return;
    }

    DBusMessageIter entry;
    DBusMessageIter variant;
    DBusMessageIter list;

    OpenEntry(dict, "filters", "a(sa(us))", &entry, &variant);
    dbus_message_iter_open_container(&variant, DBUS_TYPE_ARRAY, "(sa(us))", &list);

    char* lines = NULL;

    for (char* line = strtok_r(copy, "\n", &lines); line != NULL; line = strtok_r(NULL, "\n", &lines))
    {
        char* bar = strchr(line, '|');

        if (bar == NULL)
        {
            continue;
        }

        *bar = '\0';

        const char* name = line;
        DBusMessageIter filter;
        DBusMessageIter globs;

        dbus_message_iter_open_container(&list, DBUS_TYPE_STRUCT, NULL, &filter);
        dbus_message_iter_append_basic(&filter, DBUS_TYPE_STRING, &name);
        dbus_message_iter_open_container(&filter, DBUS_TYPE_ARRAY, "(us)", &globs);

        char* patterns = NULL;

        for (char* pattern = strtok_r(bar + 1, ";", &patterns); pattern != NULL;
            pattern = strtok_r(NULL, ";", &patterns))
        {
            char glob[512];
            const char* value = glob;
            dbus_uint32_t kind = 0;
            DBusMessageIter one;

            if (strcmp(pattern, "*.*") == 0)
            {
                strcpy(glob, "*");
            }
            else
            {
                IgnoringCase(pattern, glob, sizeof(glob));
            }

            dbus_message_iter_open_container(&globs, DBUS_TYPE_STRUCT, NULL, &one);
            dbus_message_iter_append_basic(&one, DBUS_TYPE_UINT32, &kind);
            dbus_message_iter_append_basic(&one, DBUS_TYPE_STRING, &value);
            dbus_message_iter_close_container(&globs, &one);
        }

        dbus_message_iter_close_container(&filter, &globs);
        dbus_message_iter_close_container(&list, &filter);
    }

    dbus_message_iter_close_container(&variant, &list);
    CloseEntry(dict, &entry, &variant);

    free(copy);
}

static int ReadResponse(DBusMessage* message, char** result)
{
    DBusMessageIter iter;
    dbus_uint32_t response = 2;

    if (!dbus_message_iter_init(message, &iter) || dbus_message_iter_get_arg_type(&iter) != DBUS_TYPE_UINT32)
    {
        return FAILED;
    }

    dbus_message_iter_get_basic(&iter, &response);

    if (response != 0 || !dbus_message_iter_next(&iter) || dbus_message_iter_get_arg_type(&iter) != DBUS_TYPE_ARRAY)
    {
        return CANCELLED;
    }

    Text text = { NULL, 0, 0 };
    DBusMessageIter dict;

    dbus_message_iter_recurse(&iter, &dict);

    while (dbus_message_iter_get_arg_type(&dict) == DBUS_TYPE_DICT_ENTRY)
    {
        DBusMessageIter entry;
        const char* key = NULL;

        dbus_message_iter_recurse(&dict, &entry);

        if (dbus_message_iter_get_arg_type(&entry) == DBUS_TYPE_STRING)
        {
            dbus_message_iter_get_basic(&entry, &key);
        }

        if (key != NULL && strcmp(key, "uris") == 0 && dbus_message_iter_next(&entry)
            && dbus_message_iter_get_arg_type(&entry) == DBUS_TYPE_VARIANT)
        {
            DBusMessageIter variant;
            DBusMessageIter uris;

            dbus_message_iter_recurse(&entry, &variant);

            if (dbus_message_iter_get_arg_type(&variant) == DBUS_TYPE_ARRAY)
            {
                dbus_message_iter_recurse(&variant, &uris);

                while (dbus_message_iter_get_arg_type(&uris) == DBUS_TYPE_STRING)
                {
                    const char* uri = NULL;

                    dbus_message_iter_get_basic(&uris, &uri);
                    AppendLocation(&text, uri);
                    dbus_message_iter_next(&uris);
                }
            }
        }

        dbus_message_iter_next(&dict);
    }

    if (text.length == 0)
    {
        free(text.data);

        return CANCELLED;
    }

    *result = text.data;

    return PICKED;
}

static void Watch(DBusConnection* bus, const char* handle)
{
    char rule[1024];
    DBusError error;

    dbus_error_init(&error);
    snprintf(rule, sizeof(rule), "type='signal',interface='" REQUEST "',member='Response',path='%s'", handle);
    dbus_bus_add_match(bus, rule, &error);
    dbus_error_free(&error);
}

static void SenderPart(const char* unique, char* sender, size_t size)
{
    size_t used = 0;

    for (const char* at = unique == NULL ? "" : unique; *at != '\0' && used + 1 < size; at++)
    {
        if (*at == ':')
        {
            continue;
        }

        sender[used++] = *at == '.' ? '_' : *at;
    }

    sender[used] = '\0';
}

static const char* DefaultTitle(int kind)
{
    if (kind == IXEN_PICK_SAVE)
    {
        return "Save";
    }

    return kind == IXEN_PICK_FOLDER ? "Open folder" : "Open";
}

static DBusMessage* BuildCall(const char* parent, int kind, const char* title, const char* filters,
    const char* startFolder, const char* suggestedName, const char* token)
{
    int save = kind == IXEN_PICK_SAVE;
    DBusMessage* call = dbus_message_new_method_call(PORTAL_NAME, PORTAL_PATH, FILE_CHOOSER,
        save ? "SaveFile" : "OpenFile");

    if (call == NULL)
    {
        return NULL;
    }

    const char* parentText = parent == NULL ? "" : parent;
    const char* titleText = title != NULL && title[0] != '\0' ? title : DefaultTitle(kind);
    DBusMessageIter args;
    DBusMessageIter dict;

    dbus_message_iter_init_append(call, &args);
    dbus_message_iter_append_basic(&args, DBUS_TYPE_STRING, &parentText);
    dbus_message_iter_append_basic(&args, DBUS_TYPE_STRING, &titleText);
    dbus_message_iter_open_container(&args, DBUS_TYPE_ARRAY, "{sv}", &dict);

    AppendString(&dict, "handle_token", token);
    AppendBoolean(&dict, "modal", 1);

    if (kind == IXEN_PICK_FILES)
    {
        AppendBoolean(&dict, "multiple", 1);
    }

    if (kind == IXEN_PICK_FOLDER)
    {
        AppendBoolean(&dict, "directory", 1);
    }
    else
    {
        AppendFilters(&dict, filters);
    }

    if (startFolder != NULL && startFolder[0] != '\0')
    {
        AppendBytes(&dict, "current_folder", startFolder);
    }

    if (save && suggestedName != NULL && suggestedName[0] != '\0')
    {
        AppendString(&dict, "current_name", suggestedName);
    }

    dbus_message_iter_close_container(&args, &dict);

    return call;
}

static int Await(DBusConnection* bus, const char* handle, char** result)
{
    for (;;)
    {
        DBusMessage* message;

        while ((message = dbus_connection_pop_message(bus)) != NULL)
        {
            int answered = dbus_message_is_signal(message, REQUEST, "Response")
                && dbus_message_has_path(message, handle);
            int outcome = answered ? ReadResponse(message, result) : FAILED;

            dbus_message_unref(message);

            if (answered)
            {
                return outcome;
            }
        }

        if (!dbus_connection_read_write(bus, -1))
        {
            return FAILED;
        }
    }
}

int FileChooser_Pick(const char* parent, int kind, const char* title, const char* filters,
    const char* startFolder, const char* suggestedName, char** result)
{
    *result = NULL;

    DBusError error;

    dbus_error_init(&error);

    DBusConnection* bus = dbus_bus_get_private(DBUS_BUS_SESSION, &error);

    if (bus == NULL)
    {
        dbus_error_free(&error);

        return FAILED;
    }

    dbus_connection_set_exit_on_disconnect(bus, FALSE);

    char token[64];
    char sender[128];
    char handle[512];

    snprintf(token, sizeof(token), "ixen%d_%u", (int)getpid(), __sync_add_and_fetch(&_requests, 1));
    SenderPart(dbus_bus_get_unique_name(bus), sender, sizeof(sender));
    snprintf(handle, sizeof(handle), REQUEST_ROOT "%s/%s", sender, token);
    Watch(bus, handle);

    int outcome = FAILED;
    DBusMessage* call = BuildCall(parent, kind, title, filters, startFolder, suggestedName, token);

    if (call != NULL)
    {
        DBusMessage* reply = dbus_connection_send_with_reply_and_block(bus, call, CALL_TIMEOUT, &error);

        dbus_message_unref(call);

        if (reply != NULL)
        {
            const char* returned = NULL;

            if (dbus_message_get_args(reply, NULL, DBUS_TYPE_OBJECT_PATH, &returned, DBUS_TYPE_INVALID)
                && returned != NULL && strcmp(returned, handle) != 0)
            {
                snprintf(handle, sizeof(handle), "%s", returned);
                Watch(bus, handle);
            }

            dbus_message_unref(reply);

            outcome = Await(bus, handle, result);
        }
    }

    dbus_error_free(&error);
    dbus_connection_close(bus);
    dbus_connection_unref(bus);

    return outcome;
}
