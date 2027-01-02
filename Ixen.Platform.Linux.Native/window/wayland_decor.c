#define _GNU_SOURCE

#include "wayland_decor.h"

#include <dlfcn.h>
#include <stdlib.h>
#include <string.h>

static Decor _decor;
static int _tried;
static int _loaded;

static void* Find(void* library, const char* name, int* missing)
{
    void* symbol = dlsym(library, name);

    if (symbol == NULL)
    {
        *missing = 1;
    }

    return symbol;
}

const Decor* Decor_Load(void)
{
    if (_tried)
    {
        return _loaded ? &_decor : NULL;
    }

    _tried = 1;

    const char* wanted = getenv("IXEN_DECORATIONS");

    if (wanted != NULL && strcmp(wanted, "0") == 0)
    {
        return NULL;
    }

    void* library = dlopen("libdecor-0.so.0", RTLD_NOW | RTLD_LOCAL);

    if (library == NULL)
    {
        return NULL;
    }

    int missing = 0;

    _decor.create = Find(library, "libdecor_new", &missing);
    _decor.unref = Find(library, "libdecor_unref", &missing);
    _decor.dispatch = Find(library, "libdecor_dispatch", &missing);
    _decor.decorate = Find(library, "libdecor_decorate", &missing);
    _decor.frameUnref = Find(library, "libdecor_frame_unref", &missing);
    _decor.setTitle = Find(library, "libdecor_frame_set_title", &missing);
    _decor.setAppId = Find(library, "libdecor_frame_set_app_id", &missing);
    _decor.setMinContentSize = Find(library, "libdecor_frame_set_min_content_size", &missing);
    _decor.map = Find(library, "libdecor_frame_map", &missing);
    _decor.commit = Find(library, "libdecor_frame_commit", &missing);
    _decor.setMaximized = Find(library, "libdecor_frame_set_maximized", &missing);
    _decor.unsetMaximized = Find(library, "libdecor_frame_unset_maximized", &missing);
    _decor.setFullScreen = Find(library, "libdecor_frame_set_fullscreen", &missing);
    _decor.unsetFullScreen = Find(library, "libdecor_frame_unset_fullscreen", &missing);
    _decor.setMinimized = Find(library, "libdecor_frame_set_minimized", &missing);
    _decor.stateNew = Find(library, "libdecor_state_new", &missing);
    _decor.stateFree = Find(library, "libdecor_state_free", &missing);
    _decor.contentSize = Find(library, "libdecor_configuration_get_content_size", &missing);
    _decor.windowState = Find(library, "libdecor_configuration_get_window_state", &missing);

    if (missing)
    {
        dlclose(library);
        return NULL;
    }

    _loaded = 1;

    return &_decor;
}
