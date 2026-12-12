#include "notify.h"

#include <dbus/dbus.h>

#include <string.h>

#define NOTIFY_NAME "org.freedesktop.Notifications"
#define NOTIFY_PATH "/org/freedesktop/Notifications"
#define BUS_NAME "org.freedesktop.DBus"
#define BUS_PATH "/org/freedesktop/DBus"
#define QUERY_TIMEOUT 1000

static DBusConnection* _bus = NULL;
static int _available = -1;

static DBusConnection* Bus(void)
{
    if (_bus != NULL && dbus_connection_get_is_connected(_bus))
    {
        return _bus;
    }

    if (_bus != NULL)
    {
        dbus_connection_close(_bus);
        dbus_connection_unref(_bus);
        _bus = NULL;
        _available = -1;
    }

    DBusError error;

    dbus_error_init(&error);
    _bus = dbus_bus_get_private(DBUS_BUS_SESSION, &error);
    dbus_error_free(&error);

    if (_bus != NULL)
    {
        dbus_connection_set_exit_on_disconnect(_bus, FALSE);
    }

    return _bus;
}

static int HasOwner(DBusConnection* bus)
{
    DBusError error;

    dbus_error_init(&error);

    int owned = dbus_bus_name_has_owner(bus, NOTIFY_NAME, &error) ? 1 : 0;

    dbus_error_free(&error);

    return owned;
}

static int IsActivatable(DBusConnection* bus)
{
    DBusMessage* call = dbus_message_new_method_call(BUS_NAME, BUS_PATH, BUS_NAME, "ListActivatableNames");

    if (call == NULL)
    {
        return 0;
    }

    DBusError error;

    dbus_error_init(&error);

    DBusMessage* reply = dbus_connection_send_with_reply_and_block(bus, call, QUERY_TIMEOUT, &error);

    dbus_message_unref(call);
    dbus_error_free(&error);

    if (reply == NULL)
    {
        return 0;
    }

    int found = 0;
    DBusMessageIter iterator;
    DBusMessageIter names;

    if (dbus_message_iter_init(reply, &iterator) && dbus_message_iter_get_arg_type(&iterator) == DBUS_TYPE_ARRAY)
    {
        dbus_message_iter_recurse(&iterator, &names);

        while (!found && dbus_message_iter_get_arg_type(&names) == DBUS_TYPE_STRING)
        {
            const char* name = NULL;

            dbus_message_iter_get_basic(&names, &name);

            if (name != NULL && strcmp(name, NOTIFY_NAME) == 0)
            {
                found = 1;
            }

            dbus_message_iter_next(&names);
        }
    }

    dbus_message_unref(reply);

    return found;
}

int Notify_Send(const char* application, const char* title, const char* message)
{
    DBusConnection* bus = Bus();

    if (bus == NULL)
    {
        return 0;
    }

    if (_available < 0)
    {
        _available = HasOwner(bus) || IsActivatable(bus) ? 1 : 0;
    }

    if (!_available)
    {
        return 0;
    }

    DBusMessage* call = dbus_message_new_method_call(NOTIFY_NAME, NOTIFY_PATH, NOTIFY_NAME, "Notify");

    if (call == NULL)
    {
        return 0;
    }

    const char* name = application == NULL ? "" : application;
    const char* icon = "";
    const char* summary = title == NULL ? "" : title;
    const char* body = message == NULL ? "" : message;
    dbus_uint32_t replaces = 0;
    dbus_int32_t timeout = -1;
    DBusMessageIter iterator;
    DBusMessageIter actions;
    DBusMessageIter hints;

    dbus_message_iter_init_append(call, &iterator);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_STRING, &name);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_UINT32, &replaces);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_STRING, &icon);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_STRING, &summary);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_STRING, &body);
    dbus_message_iter_open_container(&iterator, DBUS_TYPE_ARRAY, "s", &actions);
    dbus_message_iter_close_container(&iterator, &actions);
    dbus_message_iter_open_container(&iterator, DBUS_TYPE_ARRAY, "{sv}", &hints);
    dbus_message_iter_close_container(&iterator, &hints);
    dbus_message_iter_append_basic(&iterator, DBUS_TYPE_INT32, &timeout);

    dbus_message_set_no_reply(call, TRUE);

    int sent = dbus_connection_send(bus, call, NULL) ? 1 : 0;

    dbus_message_unref(call);
    dbus_connection_flush(bus);

    return sent;
}
