#include "uri_list.h"

#include <stdlib.h>
#include <string.h>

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

static size_t AppendOne(char* out, size_t used, const char* uri, size_t length)
{
    if (length == 0 || uri[0] == '#')
    {
        return used;
    }

    if (used > 0)
    {
        out[used++] = '\n';
    }

    if (length < 7 || strncmp(uri, "file://", 7) != 0)
    {
        memcpy(out + used, uri, length);

        return used + length;
    }

    const char* path = uri + 7;
    const char* end = uri + length;

    if (path < end && path[0] != '/')
    {
        while (path < end && path[0] != '/')
        {
            path++;
        }
    }

    for (const char* at = path; at < end; at++)
    {
        if (at[0] == '%' && at + 2 < end && HexValue(at[1]) >= 0 && HexValue(at[2]) >= 0)
        {
            out[used++] = (char)(HexValue(at[1]) * 16 + HexValue(at[2]));
            at += 2;
            continue;
        }

        out[used++] = *at;
    }

    return used;
}

char* UriList_ToPaths(const char* list)
{
    if (list == NULL)
    {
        return NULL;
    }

    size_t total = strlen(list);
    char* out = malloc(total + 2);

    if (out == NULL)
    {
        return NULL;
    }

    size_t used = 0;
    const char* line = list;

    while (*line != '\0')
    {
        const char* end = line;

        while (*end != '\0' && *end != '\n' && *end != '\r')
        {
            end++;
        }

        used = AppendOne(out, used, line, (size_t)(end - line));

        while (*end == '\n' || *end == '\r')
        {
            end++;
        }

        line = end;
    }

    if (used == 0)
    {
        free(out);

        return NULL;
    }

    out[used] = '\0';

    return out;
}
