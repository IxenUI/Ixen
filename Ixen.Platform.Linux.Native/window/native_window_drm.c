#define _GNU_SOURCE

#include "native_window.h"
#include "native_backend.h"

#include <xf86drm.h>
#include <xf86drmMode.h>
#include <drm_fourcc.h>
#include <libinput.h>
#include <libudev.h>
#include <xkbcommon/xkbcommon.h>

#include <dlfcn.h>
#include <errno.h>
#include <fcntl.h>
#include <linux/input-event-codes.h>
#include <linux/kd.h>
#include <linux/vt.h>
#include <locale.h>
#include <poll.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/eventfd.h>
#include <sys/ioctl.h>
#include <sys/mman.h>
#include <unistd.h>

#define BUFFER_COUNT 2
#define DEFAULT_DPI 96
#define REFERENCE_HEIGHT 540
#define DEFAULT_MAX_HEIGHT 1080
#define CURSOR_SIDE 64
#define WHEEL_NOTCH 120
#define FINGER_PER_NOTCH 10.0
#define REPEAT_DELAY_MS 400
#define REPEAT_INTERVAL_MS 40
#define MAX_CARDS 8

#define KEYSYM_RETURN 0xFF0D
#define KEYSYM_MENU 0xFF67
#define KEYSYM_BACK 0x1008FF26
#define KEYSYM_PLAY 0x1008FF14
#define KEYSYM_PAUSE 0x1008FF31

typedef struct DRMBuffer
{
    uint32_t handle;
    uint32_t framebuffer;
    uint32_t pitch;
    uint64_t size;
    unsigned char* data;
} DRMBuffer;

typedef struct DRMWindow
{
    NativeWindow base;

    int card;
    uint32_t connector;
    uint32_t crtc;
    int crtcIndex;
    drmModeModeInfo mode;
    drmModeCrtc* saved;
    DRMBuffer buffers[BUFFER_COUNT];
    DRMBuffer below;
    uint32_t plane;
    int front;
    int flipPending;
    uint32_t format;
    char path[64];

    DRMBuffer cursor;
    int hasCursor;
    int cursorShown;
    int cursorKind;
    int cursorHotspotX;
    int cursorHotspotY;

    int terminal;
    int terminalMode;
    int keyboardMode;

    struct udev* udev;
    struct libinput* input;
    struct xkb_context* xkb;
    struct xkb_keymap* keymap;
    struct xkb_state* state;

    void* pixels;
    int pixelsWidth;
    int pixelsHeight;
    int pixelsRowBytes;

    int width;
    int height;
    unsigned int dpi;

    int dirty;
    int closed;
    int wake;

    double pointerX;
    double pointerY;
    int modifiers;
    int touching;
    double fingerX;
    double fingerY;

    uint32_t repeatKey;
    long long repeatDue;

    char* clipboard;

    void (*paintCallBack)(int, int);
    void (*pointerCallBack)(int, int, int, int, int);
    void (*keyCallBack)(int, int, int, int);
    void (*textCallBack)(const char*);
    void (*wheelCallBack)(int, int, int, int, int);
} DRMWindow;

static const char* const ARROW[] =
{
    "X",
    "XX",
    "X.X",
    "X..X",
    "X...X",
    "X....X",
    "X.....X",
    "X......X",
    "X.......X",
    "X........X",
    "X.........X",
    "X......XXXXX",
    "X...X..X",
    "X..XX..X",
    "X.X  X..X",
    "XX   X..X",
    "X     X..X",
    "      X..X",
    "       XX",
    NULL
};

static void DestroyBuffer(int card, DRMBuffer* buffer)
{
    if (buffer->data != NULL)
    {
        munmap(buffer->data, buffer->size);
        buffer->data = NULL;
    }

    if (buffer->framebuffer != 0)
    {
        drmModeRmFB(card, buffer->framebuffer);
        buffer->framebuffer = 0;
    }

    if (buffer->handle != 0)
    {
        struct drm_mode_destroy_dumb destroy;

        memset(&destroy, 0, sizeof(destroy));
        destroy.handle = buffer->handle;
        drmIoctl(card, DRM_IOCTL_MODE_DESTROY_DUMB, &destroy);
        buffer->handle = 0;
    }
}

static int CreateBuffer(int card, DRMBuffer* buffer, int width, int height, uint32_t format, int framed)
{
    struct drm_mode_create_dumb create;
    struct drm_mode_map_dumb map;

    memset(buffer, 0, sizeof(*buffer));
    memset(&create, 0, sizeof(create));

    create.width = (uint32_t)width;
    create.height = (uint32_t)height;
    create.bpp = 32;

    if (drmIoctl(card, DRM_IOCTL_MODE_CREATE_DUMB, &create) != 0)
    {
        return 0;
    }

    buffer->handle = create.handle;
    buffer->pitch = create.pitch;
    buffer->size = create.size;

    if (framed)
    {
        uint32_t handles[4] = { create.handle, 0, 0, 0 };
        uint32_t pitches[4] = { create.pitch, 0, 0, 0 };
        uint32_t offsets[4] = { 0, 0, 0, 0 };

        if (drmModeAddFB2(card, (uint32_t)width, (uint32_t)height, format, handles, pitches, offsets,
            &buffer->framebuffer, 0) != 0)
        {
            DestroyBuffer(card, buffer);
            return 0;
        }
    }

    memset(&map, 0, sizeof(map));
    map.handle = create.handle;

    if (drmIoctl(card, DRM_IOCTL_MODE_MAP_DUMB, &map) != 0)
    {
        DestroyBuffer(card, buffer);
        return 0;
    }

    void* data = mmap(NULL, create.size, PROT_READ | PROT_WRITE, MAP_SHARED, card, (off_t)map.offset);

    if (data == MAP_FAILED)
    {
        DestroyBuffer(card, buffer);
        return 0;
    }

    buffer->data = data;
    memset(buffer->data, 0, buffer->size);

    return 1;
}

static int ParseMode(const char* text, int* width, int* height)
{
    return text != NULL && sscanf(text, "%dx%d", width, height) == 2 && *width > 0 && *height > 0;
}

static int MaximumHeight(void)
{
    const char* text = getenv("IXEN_DRM_MAX_HEIGHT");

    if (text != NULL && atoi(text) > 0)
    {
        return atoi(text);
    }

    return DEFAULT_MAX_HEIGHT;
}

static int PickMode(drmModeConnector* connector, drmModeModeInfo* chosen)
{
    int wantedWidth = 0;
    int wantedHeight = 0;

    if (ParseMode(getenv("IXEN_DRM_MODE"), &wantedWidth, &wantedHeight))
    {
        for (int index = 0; index < connector->count_modes; index++)
        {
            drmModeModeInfo* mode = &connector->modes[index];

            if (mode->hdisplay == wantedWidth && mode->vdisplay == wantedHeight)
            {
                *chosen = *mode;
                return 1;
            }
        }

        fprintf(stderr, "Ixen: the screen offers no %dx%d mode; using its own choice.\n",
            wantedWidth, wantedHeight);
    }

    drmModeModeInfo* preferred = NULL;

    for (int index = 0; index < connector->count_modes; index++)
    {
        if ((connector->modes[index].type & DRM_MODE_TYPE_PREFERRED) != 0)
        {
            preferred = &connector->modes[index];
            break;
        }
    }

    if (preferred == NULL)
    {
        preferred = &connector->modes[0];
    }

    int limit = MaximumHeight();

    if (preferred->vdisplay <= limit)
    {
        *chosen = *preferred;
        return 1;
    }

    drmModeModeInfo* best = NULL;

    for (int index = 0; index < connector->count_modes; index++)
    {
        drmModeModeInfo* mode = &connector->modes[index];

        if (mode->vdisplay > limit)
        {
            continue;
        }

        if (best == NULL || mode->vdisplay > best->vdisplay
            || (mode->vdisplay == best->vdisplay && mode->hdisplay > best->hdisplay)
            || (mode->vdisplay == best->vdisplay && mode->hdisplay == best->hdisplay
                && mode->vrefresh > best->vrefresh && mode->vrefresh <= preferred->vrefresh))
        {
            best = mode;
        }
    }

    *chosen = best != NULL ? *best : *preferred;

    return 1;
}

static int CrtcIndex(drmModeRes* resources, uint32_t crtc)
{
    for (int index = 0; index < resources->count_crtcs; index++)
    {
        if (resources->crtcs[index] == crtc)
        {
            return index;
        }
    }

    return -1;
}

static uint32_t CrtcFor(int card, drmModeRes* resources, drmModeConnector* connector)
{
    if (connector->encoder_id != 0)
    {
        drmModeEncoder* encoder = drmModeGetEncoder(card, connector->encoder_id);

        if (encoder != NULL)
        {
            uint32_t crtc = encoder->crtc_id;

            drmModeFreeEncoder(encoder);

            if (crtc != 0)
            {
                return crtc;
            }
        }
    }

    for (int index = 0; index < connector->count_encoders; index++)
    {
        drmModeEncoder* encoder = drmModeGetEncoder(card, connector->encoders[index]);

        if (encoder == NULL)
        {
            continue;
        }

        for (int crtc = 0; crtc < resources->count_crtcs; crtc++)
        {
            if ((encoder->possible_crtcs & (1u << crtc)) != 0)
            {
                uint32_t identifier = resources->crtcs[crtc];

                drmModeFreeEncoder(encoder);

                return identifier;
            }
        }

        drmModeFreeEncoder(encoder);
    }

    return 0;
}

static drmModePropertyRes* PropertyOf(int card, uint32_t object, const char* name, uint64_t* value)
{
    drmModeObjectProperties* properties = drmModeObjectGetProperties(card, object, DRM_MODE_OBJECT_PLANE);
    drmModePropertyRes* found = NULL;

    for (uint32_t index = 0; properties != NULL && index < properties->count_props && found == NULL; index++)
    {
        drmModePropertyRes* property = drmModeGetProperty(card, properties->props[index]);

        if (property != NULL && strcmp(property->name, name) == 0)
        {
            found = property;
            *value = properties->prop_values[index];
        }
        else
        {
            drmModeFreeProperty(property);
        }
    }

    drmModeFreeObjectProperties(properties);

    return found;
}

static int IsOverlay(int card, uint32_t plane)
{
    uint64_t type = 0;
    drmModePropertyRes* property = PropertyOf(card, plane, "type", &type);

    drmModeFreeProperty(property);

    return property != NULL && type == DRM_PLANE_TYPE_OVERLAY;
}

static int Carries(drmModePlane* plane, uint32_t format)
{
    for (uint32_t index = 0; index < plane->count_formats; index++)
    {
        if (plane->formats[index] == format)
        {
            return 1;
        }
    }

    return 0;
}

static void RaisePlane(int card, uint32_t plane)
{
    uint64_t current = 0;
    drmModePropertyRes* property = PropertyOf(card, plane, "zpos", &current);

    if (property == NULL)
    {
        return;
    }

    if ((property->flags & DRM_MODE_PROP_IMMUTABLE) == 0 && (property->flags & DRM_MODE_PROP_RANGE) != 0
        && property->count_values == 2)
    {
        drmModeObjectSetProperty(card, plane, DRM_MODE_OBJECT_PLANE, property->prop_id, property->values[1]);
    }

    drmModeFreeProperty(property);
}

static uint32_t TopPlane(DRMWindow* window)
{
    const char* forced = getenv("IXEN_DRM_PLANE");

    if (forced != NULL && strcmp(forced, "primary") == 0)
    {
        return 0;
    }

    drmModePlaneRes* planes = drmModeGetPlaneResources(window->card);
    uint32_t chosen = 0;

    for (uint32_t index = 0; planes != NULL && index < planes->count_planes; index++)
    {
        drmModePlane* plane = drmModeGetPlane(window->card, planes->planes[index]);

        if (plane == NULL)
        {
            continue;
        }

        if ((plane->possible_crtcs & (1u << window->crtcIndex)) != 0 && Carries(plane, DRM_FORMAT_ARGB8888)
            && IsOverlay(window->card, plane->plane_id))
        {
            chosen = plane->plane_id;
        }

        drmModeFreePlane(plane);
    }

    drmModeFreePlaneResources(planes);

    return chosen;
}

static int OpenScreen(DRMWindow* window, const char* path)
{
    int card = open(path, O_RDWR | O_CLOEXEC);

    if (card < 0)
    {
        return 0;
    }

    drmModeRes* resources = drmModeGetResources(card);

    if (resources == NULL)
    {
        close(card);
        return 0;
    }

    for (int index = 0; index < resources->count_connectors; index++)
    {
        drmModeConnector* connector = drmModeGetConnector(card, resources->connectors[index]);

        if (connector == NULL)
        {
            continue;
        }

        if (connector->connection == DRM_MODE_CONNECTED && connector->count_modes > 0)
        {
            uint32_t crtc = CrtcFor(card, resources, connector);

            if (crtc != 0 && CrtcIndex(resources, crtc) >= 0 && PickMode(connector, &window->mode))
            {
                window->card = card;
                window->connector = connector->connector_id;
                window->crtc = crtc;
                window->crtcIndex = CrtcIndex(resources, crtc);
                snprintf(window->path, sizeof(window->path), "%s", path);

                drmModeFreeConnector(connector);
                drmModeFreeResources(resources);

                return 1;
            }
        }

        drmModeFreeConnector(connector);
    }

    drmModeFreeResources(resources);
    close(card);

    return 0;
}

static int FindScreen(DRMWindow* window)
{
    const char* forced = getenv("IXEN_DRM_DEVICE");

    if (forced != NULL && forced[0] != 0)
    {
        return OpenScreen(window, forced);
    }

    char path[32];

    for (int index = 0; index < MAX_CARDS; index++)
    {
        snprintf(path, sizeof(path), "/dev/dri/card%d", index);

        if (OpenScreen(window, path))
        {
            return 1;
        }
    }

    return 0;
}

static unsigned int DpiOf(int height)
{
    const char* forced = getenv("IXEN_DPI");

    if (forced != NULL && atoi(forced) > 0)
    {
        return (unsigned int)atoi(forced);
    }

    if (height <= REFERENCE_HEIGHT)
    {
        return DEFAULT_DPI;
    }

    return (unsigned int)(DEFAULT_DPI * height / REFERENCE_HEIGHT);
}

static void TakeTerminal(DRMWindow* window)
{
    window->terminal = -1;

    int terminal = open("/dev/tty", O_RDWR | O_CLOEXEC);

    if (terminal < 0)
    {
        return;
    }

    struct vt_mode mode;

    if (ioctl(terminal, VT_GETMODE, &mode) != 0
        || ioctl(terminal, KDGETMODE, &window->terminalMode) != 0
        || ioctl(terminal, KDGKBMODE, &window->keyboardMode) != 0)
    {
        close(terminal);
        return;
    }

    ioctl(terminal, KDSETMODE, KD_GRAPHICS);
    ioctl(terminal, KDSKBMODE, K_OFF);

    window->terminal = terminal;
}

static void GiveTerminalBack(DRMWindow* window)
{
    if (window->terminal < 0)
    {
        return;
    }

    ioctl(window->terminal, KDSKBMODE, window->keyboardMode);
    ioctl(window->terminal, KDSETMODE, window->terminalMode);
    close(window->terminal);

    window->terminal = -1;
}

static int OpenRestricted(const char* path, int flags, void* data)
{
    (void)data;

    int file = open(path, flags | O_CLOEXEC);

    return file < 0 ? -errno : file;
}

static void CloseRestricted(int file, void* data)
{
    (void)data;

    close(file);
}

static const struct libinput_interface INPUT_INTERFACE =
{
    OpenRestricted,
    CloseRestricted
};

static char* SettingOf(const char* text, const char* name)
{
    size_t length = strlen(name);
    const char* line = text;

    while (line != NULL && *line != 0)
    {
        if (strncmp(line, name, length) == 0 && line[length] == '=')
        {
            const char* value = line + length + 1;

            if (*value == '"')
            {
                value++;
            }

            size_t size = strcspn(value, "\"\n");
            char* result = malloc(size + 1);

            if (result != NULL)
            {
                memcpy(result, value, size);
                result[size] = 0;
            }

            return result;
        }

        line = strchr(line, '\n');

        if (line != NULL)
        {
            line++;
        }
    }

    return NULL;
}

static struct xkb_keymap* SystemKeymap(struct xkb_context* context)
{
    if (getenv("XKB_DEFAULT_LAYOUT") != NULL)
    {
        return xkb_keymap_new_from_names(context, NULL, XKB_KEYMAP_COMPILE_NO_FLAGS);
    }

    FILE* file = fopen("/etc/default/keyboard", "r");

    if (file == NULL)
    {
        return xkb_keymap_new_from_names(context, NULL, XKB_KEYMAP_COMPILE_NO_FLAGS);
    }

    char text[2048];
    size_t read = fread(text, 1, sizeof(text) - 1, file);

    fclose(file);
    text[read] = 0;

    struct xkb_rule_names names;

    memset(&names, 0, sizeof(names));

    char* model = SettingOf(text, "XKBMODEL");
    char* layout = SettingOf(text, "XKBLAYOUT");
    char* variant = SettingOf(text, "XKBVARIANT");
    char* options = SettingOf(text, "XKBOPTIONS");

    names.model = model;
    names.layout = layout;
    names.variant = variant;
    names.options = options;

    struct xkb_keymap* keymap = xkb_keymap_new_from_names(context, &names, XKB_KEYMAP_COMPILE_NO_FLAGS);

    free(model);
    free(layout);
    free(variant);
    free(options);

    if (keymap == NULL)
    {
        keymap = xkb_keymap_new_from_names(context, NULL, XKB_KEYMAP_COMPILE_NO_FLAGS);
    }

    return keymap;
}

static void OpenInput(DRMWindow* window)
{
    window->udev = udev_new();

    if (window->udev == NULL)
    {
        return;
    }

    window->input = libinput_udev_create_context(&INPUT_INTERFACE, window, window->udev);

    if (window->input == NULL)
    {
        return;
    }

    const char* seat = getenv("XDG_SEAT");

    if (libinput_udev_assign_seat(window->input, seat == NULL ? "seat0" : seat) != 0)
    {
        fprintf(stderr, "Ixen: libinput could not read the input devices; the user needs the "
            "input group.\n");
        libinput_unref(window->input);
        window->input = NULL;
        return;
    }

    setlocale(LC_CTYPE, "");

    window->xkb = xkb_context_new(XKB_CONTEXT_NO_FLAGS);

    if (window->xkb != NULL)
    {
        window->keymap = SystemKeymap(window->xkb);

        if (window->keymap != NULL)
        {
            window->state = xkb_state_new(window->keymap);
        }
    }
}

static void DrawArrow(DRMWindow* window)
{
    uint32_t* pixels = (uint32_t*)window->cursor.data;
    int stride = (int)(window->cursor.pitch / 4);

    memset(window->cursor.data, 0, window->cursor.size);

    for (int row = 0; ARROW[row] != NULL; row++)
    {
        for (int column = 0; ARROW[row][column] != 0; column++)
        {
            char cell = ARROW[row][column];

            if (cell == 'X')
            {
                pixels[row * stride + column] = 0xFF000000;
            }
            else if (cell == '.')
            {
                pixels[row * stride + column] = 0xFFFFFFFF;
            }
        }
    }

    window->cursorHotspotX = 0;
    window->cursorHotspotY = 0;
}

static void PlaceCursor(DRMWindow* window)
{
    if (!window->hasCursor || !window->cursorShown)
    {
        return;
    }

    drmModeMoveCursor(window->card, window->crtc, (int)window->pointerX - window->cursorHotspotX,
        (int)window->pointerY - window->cursorHotspotY);
}

static void ShowCursor(DRMWindow* window, int shown)
{
    if (!window->hasCursor)
    {
        return;
    }

    shown = shown && window->cursorKind != IXEN_CURSOR_HIDDEN;

    if (shown == window->cursorShown)
    {
        return;
    }

    window->cursorShown = shown;

    if (drmModeSetCursor(window->card, window->crtc, shown ? window->cursor.handle : 0,
        CURSOR_SIDE, CURSOR_SIDE) != 0)
    {
        window->hasCursor = 0;
        window->cursorShown = 0;
        return;
    }

    PlaceCursor(window);
}

static void UpdateModifiers(DRMWindow* window)
{
    int result = 0;

    if (window->state != NULL)
    {
        if (xkb_state_mod_name_is_active(window->state, XKB_MOD_NAME_SHIFT, XKB_STATE_MODS_EFFECTIVE) > 0)
        {
            result |= IXEN_MOD_SHIFT;
        }

        if (xkb_state_mod_name_is_active(window->state, XKB_MOD_NAME_CTRL, XKB_STATE_MODS_EFFECTIVE) > 0)
        {
            result |= IXEN_MOD_CONTROL;
        }

        if (xkb_state_mod_name_is_active(window->state, XKB_MOD_NAME_ALT, XKB_STATE_MODS_EFFECTIVE) > 0)
        {
            result |= IXEN_MOD_ALT;
        }

        if (xkb_state_mod_name_is_active(window->state, XKB_MOD_NAME_LOGO, XKB_STATE_MODS_EFFECTIVE) > 0)
        {
            result |= IXEN_MOD_META;
        }
    }

    window->modifiers = result;
}

static int RemoteKey(uint32_t code)
{
    switch (code)
    {
        case KEY_OK:
        case KEY_SELECT:
            return KEYSYM_RETURN;
        case KEY_BACK:
        case KEY_EXIT:
            return KEYSYM_BACK;
        case KEY_PLAYPAUSE:
        case KEY_PLAY:
            return KEYSYM_PLAY;
        case KEY_PAUSECD:
            return KEYSYM_PAUSE;
        case KEY_MENU:
            return KEYSYM_MENU;
        default:
            return 0;
    }
}

static int IsNamed(xkb_keysym_t symbol)
{
    return (symbol >= 0x30 && symbol <= 0x39)
        || (symbol >= 0x41 && symbol <= 0x5A)
        || (symbol >= 0x61 && symbol <= 0x7A)
        || symbol == 0x20
        || (symbol >= 0xFE00 && symbol <= 0xFFFF);
}

static xkb_keysym_t SymbolAt(DRMWindow* window, xkb_keycode_t code, int level)
{
    const xkb_keysym_t* symbols = NULL;
    xkb_layout_index_t layout = xkb_state_key_get_layout(window->state, code);

    int count = xkb_keymap_key_get_syms_by_level(window->keymap, code, layout,
        (xkb_level_index_t)level, &symbols);

    return count > 0 ? symbols[0] : XKB_KEY_NoSymbol;
}

static int KeySymOf(DRMWindow* window, uint32_t code)
{
    int remote = RemoteKey(code);

    if (remote != 0)
    {
        return remote;
    }

    if (window->state == NULL || window->keymap == NULL)
    {
        return 0;
    }

    xkb_keycode_t keycode = code + 8;
    xkb_keysym_t symbol = SymbolAt(window, keycode, 0);

    if (IsNamed(symbol))
    {
        return (int)symbol;
    }

    xkb_keysym_t shifted = SymbolAt(window, keycode, 1);

    if (shifted >= 0x30 && shifted <= 0x39)
    {
        return (int)shifted;
    }

    return (int)symbol;
}

static void SendKey(DRMWindow* window, uint32_t code, int kind, int repeat)
{
    if (window->keyCallBack != NULL)
    {
        window->keyCallBack(kind, KeySymOf(window, code), window->modifiers, repeat);
    }
}

static void SendText(DRMWindow* window, uint32_t code)
{
    if (window->textCallBack == NULL || window->state == NULL || RemoteKey(code) != 0)
    {
        return;
    }

    char buffer[64];
    int length = xkb_state_key_get_utf8(window->state, code + 8, buffer, sizeof(buffer));

    if (length <= 0 || (size_t)length >= sizeof(buffer))
    {
        return;
    }

    window->textCallBack(buffer);
}

static void SendPointer(DRMWindow* window, int kind, int button)
{
    if (window->pointerCallBack != NULL)
    {
        window->pointerCallBack(kind, (int)window->pointerX, (int)window->pointerY, button, window->modifiers);
    }
}

static int ButtonOf(uint32_t button)
{
    switch (button)
    {
        case BTN_LEFT: return IXEN_BUTTON_LEFT;
        case BTN_MIDDLE: return IXEN_BUTTON_MIDDLE;
        case BTN_RIGHT: return IXEN_BUTTON_RIGHT;
        default: return IXEN_BUTTON_NONE;
    }
}

static void MovePointer(DRMWindow* window, double x, double y)
{
    window->pointerX = x < 0 ? 0 : (x > window->width - 1 ? window->width - 1 : x);
    window->pointerY = y < 0 ? 0 : (y > window->height - 1 ? window->height - 1 : y);

    ShowCursor(window, 1);
    PlaceCursor(window);
    SendPointer(window, IXEN_POINTER_MOVE, IXEN_BUTTON_NONE);
}

static void OnKey(DRMWindow* window, struct libinput_event_keyboard* event)
{
    uint32_t code = libinput_event_keyboard_get_key(event);
    int pressed = libinput_event_keyboard_get_key_state(event) == LIBINPUT_KEY_STATE_PRESSED;

    if (window->state != NULL)
    {
        xkb_state_update_key(window->state, code + 8, pressed ? XKB_KEY_DOWN : XKB_KEY_UP);
        UpdateModifiers(window);
    }

    if (pressed)
    {
        SendKey(window, code, IXEN_KEY_DOWN, 0);
        SendText(window, code);

        int repeats = window->keymap == NULL || RemoteKey(code) != 0
            || xkb_keymap_key_repeats(window->keymap, code + 8);

        window->repeatKey = repeats ? code : 0;
        window->repeatDue = NT_Now() + REPEAT_DELAY_MS;
    }
    else
    {
        if (window->repeatKey == code)
        {
            window->repeatKey = 0;
        }

        SendKey(window, code, IXEN_KEY_UP, 0);
    }
}

static void OnWheel(DRMWindow* window, struct libinput_event_pointer* event, int finger)
{
    int deltaX = 0;
    int deltaY = 0;

    if (libinput_event_pointer_has_axis(event, LIBINPUT_POINTER_AXIS_SCROLL_VERTICAL))
    {
        double value = finger
            ? libinput_event_pointer_get_scroll_value(event, LIBINPUT_POINTER_AXIS_SCROLL_VERTICAL)
                / FINGER_PER_NOTCH * WHEEL_NOTCH
            : libinput_event_pointer_get_scroll_value_v120(event, LIBINPUT_POINTER_AXIS_SCROLL_VERTICAL);

        deltaY = -(int)value;
    }

    if (libinput_event_pointer_has_axis(event, LIBINPUT_POINTER_AXIS_SCROLL_HORIZONTAL))
    {
        double value = finger
            ? libinput_event_pointer_get_scroll_value(event, LIBINPUT_POINTER_AXIS_SCROLL_HORIZONTAL)
                / FINGER_PER_NOTCH * WHEEL_NOTCH
            : libinput_event_pointer_get_scroll_value_v120(event, LIBINPUT_POINTER_AXIS_SCROLL_HORIZONTAL);

        deltaX = (int)value;
    }

    if ((deltaX != 0 || deltaY != 0) && window->wheelCallBack != NULL)
    {
        window->wheelCallBack((int)window->pointerX, (int)window->pointerY, deltaX, deltaY, window->modifiers);
    }
}

static void OnTouch(DRMWindow* window, struct libinput_event* event, enum libinput_event_type type)
{
    struct libinput_event_touch* touch = libinput_event_get_touch_event(event);

    if (type == LIBINPUT_EVENT_TOUCH_FRAME || type == LIBINPUT_EVENT_TOUCH_CANCEL)
    {
        if (type == LIBINPUT_EVENT_TOUCH_CANCEL && window->touching)
        {
            window->touching = 0;
            SendPointer(window, IXEN_POINTER_CAPTURELOST, IXEN_BUTTON_LEFT);
        }

        return;
    }

    if (libinput_event_touch_get_seat_slot(touch) != 0)
    {
        return;
    }

    if (type == LIBINPUT_EVENT_TOUCH_UP)
    {
        if (window->touching)
        {
            window->touching = 0;
            SendPointer(window, IXEN_POINTER_UP, IXEN_BUTTON_LEFT);
            SendPointer(window, IXEN_POINTER_LEAVE, IXEN_BUTTON_NONE);
        }

        return;
    }

    window->pointerX = libinput_event_touch_get_x_transformed(touch, (uint32_t)window->width);
    window->pointerY = libinput_event_touch_get_y_transformed(touch, (uint32_t)window->height);

    if (type == LIBINPUT_EVENT_TOUCH_DOWN)
    {
        window->touching = 1;
        SendPointer(window, IXEN_POINTER_MOVE, IXEN_BUTTON_NONE);
        SendPointer(window, IXEN_POINTER_DOWN, IXEN_BUTTON_LEFT);
    }
    else if (window->touching)
    {
        SendPointer(window, IXEN_POINTER_MOVE, IXEN_BUTTON_NONE);
    }
}

static void ReadInput(DRMWindow* window)
{
    if (window->input == NULL)
    {
        return;
    }

    libinput_dispatch(window->input);

    struct libinput_event* event;

    while ((event = libinput_get_event(window->input)) != NULL)
    {
        enum libinput_event_type type = libinput_event_get_type(event);

        switch (type)
        {
            case LIBINPUT_EVENT_KEYBOARD_KEY:
                OnKey(window, libinput_event_get_keyboard_event(event));
                break;

            case LIBINPUT_EVENT_POINTER_MOTION:
            {
                struct libinput_event_pointer* pointer = libinput_event_get_pointer_event(event);

                MovePointer(window, window->pointerX + libinput_event_pointer_get_dx(pointer),
                    window->pointerY + libinput_event_pointer_get_dy(pointer));
                break;
            }

            case LIBINPUT_EVENT_POINTER_MOTION_ABSOLUTE:
            {
                struct libinput_event_pointer* pointer = libinput_event_get_pointer_event(event);

                MovePointer(window,
                    libinput_event_pointer_get_absolute_x_transformed(pointer, (uint32_t)window->width),
                    libinput_event_pointer_get_absolute_y_transformed(pointer, (uint32_t)window->height));
                break;
            }

            case LIBINPUT_EVENT_POINTER_BUTTON:
            {
                struct libinput_event_pointer* pointer = libinput_event_get_pointer_event(event);
                int button = ButtonOf(libinput_event_pointer_get_button(pointer));

                if (button != IXEN_BUTTON_NONE)
                {
                    ShowCursor(window, 1);
                    SendPointer(window, libinput_event_pointer_get_button_state(pointer)
                        == LIBINPUT_BUTTON_STATE_PRESSED ? IXEN_POINTER_DOWN : IXEN_POINTER_UP, button);
                }

                break;
            }

            case LIBINPUT_EVENT_POINTER_SCROLL_WHEEL:
                OnWheel(window, libinput_event_get_pointer_event(event), 0);
                break;

            case LIBINPUT_EVENT_POINTER_SCROLL_FINGER:
                OnWheel(window, libinput_event_get_pointer_event(event), 1);
                break;

            case LIBINPUT_EVENT_TOUCH_DOWN:
            case LIBINPUT_EVENT_TOUCH_MOTION:
            case LIBINPUT_EVENT_TOUCH_UP:
            case LIBINPUT_EVENT_TOUCH_CANCEL:
            case LIBINPUT_EVENT_TOUCH_FRAME:
                OnTouch(window, event, type);
                break;

            default:
                break;
        }

        libinput_event_destroy(event);
    }
}

static int RepeatWait(DRMWindow* window)
{
    if (window->repeatKey == 0)
    {
        return -1;
    }

    long long wait = window->repeatDue - NT_Now();

    return wait <= 0 ? 0 : (int)wait;
}

static void FireRepeat(DRMWindow* window)
{
    if (window->repeatKey == 0 || NT_Now() < window->repeatDue)
    {
        return;
    }

    SendKey(window, window->repeatKey, IXEN_KEY_DOWN, 1);
    SendText(window, window->repeatKey);

    window->repeatDue = NT_Now() + REPEAT_INTERVAL_MS;
}

static void OnFlip(int card, unsigned int sequence, unsigned int seconds, unsigned int microseconds, void* data)
{
    (void)card;
    (void)sequence;
    (void)seconds;
    (void)microseconds;

    DRMWindow* window = data;

    window->flipPending = 0;
    window->front = 1 - window->front;
}

static void Paint(DRMWindow* window)
{
    if (window->paintCallBack == NULL)
    {
        return;
    }

    window->paintCallBack(window->width, window->height);

    if (window->pixels == NULL)
    {
        return;
    }

    DRMBuffer* back = &window->buffers[1 - window->front];
    int rows = window->pixelsHeight < window->height ? window->pixelsHeight : window->height;
    int columns = window->pixelsWidth < window->width ? window->pixelsWidth : window->width;
    size_t span = (size_t)columns * 4;

    for (int row = 0; row < rows; row++)
    {
        memcpy(back->data + (size_t)back->pitch * (size_t)row,
            (unsigned char*)window->pixels + (size_t)window->pixelsRowBytes * (size_t)row, span);
    }

    if (window->plane != 0)
    {
        if (drmModeSetPlane(window->card, window->plane, window->crtc, back->framebuffer, 0, 0, 0,
            (uint32_t)window->width, (uint32_t)window->height, 0, 0, (uint32_t)window->width << 16,
            (uint32_t)window->height << 16) == 0)
        {
            window->front = 1 - window->front;
        }

        return;
    }

    if (drmModePageFlip(window->card, window->crtc, back->framebuffer, DRM_MODE_PAGE_FLIP_EVENT, window) == 0)
    {
        window->flipPending = 1;
        return;
    }

    if (drmModeSetCrtc(window->card, window->crtc, back->framebuffer, 0, 0, &window->connector, 1,
        &window->mode) == 0)
    {
        window->front = 1 - window->front;
    }
}

static void Lend(DRMWindow* window, int card)
{
    void (*lend)(int, const char*) = (void (*)(int, const char*))dlsym(RTLD_DEFAULT, "ixen_drm_share_lend");

    if (lend != NULL)
    {
        lend(card, window->path);
    }
}

static void Drain(DRMWindow* window)
{
    uint64_t count = 0;

    while (read(window->wake, &count, sizeof(count)) == sizeof(count))
    {
    }
}

static void ReleaseScreen(DRMWindow* window)
{
    if (window->card < 0)
    {
        return;
    }

    Lend(window, -1);

    if (window->hasCursor)
    {
        drmModeSetCursor(window->card, window->crtc, 0, 0, 0);
    }

    if (window->plane != 0)
    {
        drmModeSetPlane(window->card, window->plane, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    if (window->saved != NULL)
    {
        drmModeSetCrtc(window->card, window->saved->crtc_id, window->saved->buffer_id, window->saved->x,
            window->saved->y, &window->connector, 1, &window->saved->mode);
        drmModeFreeCrtc(window->saved);
        window->saved = NULL;
    }

    for (int index = 0; index < BUFFER_COUNT; index++)
    {
        DestroyBuffer(window->card, &window->buffers[index]);
    }

    DestroyBuffer(window->card, &window->cursor);
    DestroyBuffer(window->card, &window->below);

    close(window->card);
    window->card = -1;
}

static void ReleaseInput(DRMWindow* window)
{
    if (window->state != NULL)
    {
        xkb_state_unref(window->state);
        window->state = NULL;
    }

    if (window->keymap != NULL)
    {
        xkb_keymap_unref(window->keymap);
        window->keymap = NULL;
    }

    if (window->xkb != NULL)
    {
        xkb_context_unref(window->xkb);
        window->xkb = NULL;
    }

    if (window->input != NULL)
    {
        libinput_unref(window->input);
        window->input = NULL;
    }

    if (window->udev != NULL)
    {
        udev_unref(window->udev);
        window->udev = NULL;
    }
}

NativeWindow* DRM_Create(const char* title, int width, int height)
{
    (void)title;
    (void)width;
    (void)height;

    DRMWindow* window = calloc(1, sizeof(DRMWindow));

    if (window == NULL)
    {
        return NULL;
    }

    window->base.backend = &DRM_Backend;
    window->card = -1;
    window->terminal = -1;

    if (!FindScreen(window))
    {
        fprintf(stderr, "Ixen: no screen was found under /dev/dri (the user needs the video group).\n");
        free(window);
        return NULL;
    }

    window->width = window->mode.hdisplay;
    window->height = window->mode.vdisplay;
    window->dpi = DpiOf(window->height);

    drmSetClientCap(window->card, DRM_CLIENT_CAP_UNIVERSAL_PLANES, 1);
    window->plane = TopPlane(window);

    if (window->plane != 0
        && !CreateBuffer(window->card, &window->below, window->width, window->height, DRM_FORMAT_XRGB8888, 1))
    {
        window->plane = 0;
    }

    window->format = window->plane != 0 || getenv("IXEN_DRM_ALPHA") != NULL
        ? DRM_FORMAT_ARGB8888 : DRM_FORMAT_XRGB8888;

    for (int index = 0; index < BUFFER_COUNT; index++)
    {
        if (!CreateBuffer(window->card, &window->buffers[index], window->width, window->height, window->format, 1))
        {
            fprintf(stderr, "Ixen: the screen refused a %dx%d buffer.\n", window->width, window->height);
            ReleaseScreen(window);
            free(window);
            return NULL;
        }
    }

    window->saved = drmModeGetCrtc(window->card, window->crtc);

    uint32_t first = window->plane != 0 ? window->below.framebuffer : window->buffers[0].framebuffer;

    if (drmModeSetCrtc(window->card, window->crtc, first, 0, 0, &window->connector, 1, &window->mode) != 0)
    {
        fprintf(stderr, "Ixen: the screen could not be taken (%s); another program may hold it.\n",
            strerror(errno));
        ReleaseScreen(window);
        free(window);
        return NULL;
    }

    window->front = 0;

    if (window->plane != 0)
    {
        RaisePlane(window->card, window->plane);

        if (drmModeSetPlane(window->card, window->plane, window->crtc, window->buffers[0].framebuffer, 0, 0, 0,
            (uint32_t)window->width, (uint32_t)window->height, 0, 0, (uint32_t)window->width << 16,
            (uint32_t)window->height << 16) != 0)
        {
            fprintf(stderr, "Ixen: the plane %u refused the interface (%s); drawing on the primary plane.\n",
                window->plane, strerror(errno));
            window->plane = 0;
            drmModeSetCrtc(window->card, window->crtc, window->buffers[0].framebuffer, 0, 0, &window->connector, 1,
                &window->mode);
        }
    }

    Lend(window, window->card);

    if (CreateBuffer(window->card, &window->cursor, CURSOR_SIDE, CURSOR_SIDE, DRM_FORMAT_ARGB8888, 0))
    {
        window->hasCursor = 1;
        DrawArrow(window);
    }

    TakeTerminal(window);
    OpenInput(window);

    window->pointerX = window->width / 2.0;
    window->pointerY = window->height / 2.0;
    window->wake = eventfd(0, EFD_CLOEXEC | EFD_NONBLOCK);
    window->dirty = 1;

    return &window->base;
}

static int DRM_Run(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL)
    {
        return 0;
    }

    drmEventContext events;

    memset(&events, 0, sizeof(events));
    events.version = 2;
    events.page_flip_handler = OnFlip;

    struct pollfd watched[3 + NW_PREFERENCE_MAX_FDS];

    while (!window->closed)
    {
        NT_Fire(&window->closed);
        FireRepeat(window);

        if (window->dirty && !window->flipPending && !window->closed)
        {
            window->dirty = 0;
            Paint(window);
        }

        if (window->closed)
        {
            break;
        }

        int count = 0;
        int cardIndex = -1;

        if (window->plane == 0)
        {
            cardIndex = count;
            watched[count].fd = window->card;
            watched[count].events = POLLIN;
            watched[count].revents = 0;
            count++;
        }

        watched[count].fd = window->wake;
        watched[count].events = POLLIN;
        watched[count].revents = 0;
        count++;

        int inputIndex = -1;

        if (window->input != NULL)
        {
            inputIndex = count;
            watched[count].fd = libinput_get_fd(window->input);
            watched[count].events = POLLIN;
            watched[count].revents = 0;
            count++;
        }

        int preferenceFds[NW_PREFERENCE_MAX_FDS];
        int preferences = NW_PreferenceFds(preferenceFds, NW_PREFERENCE_MAX_FDS);

        for (int index = 0; index < preferences; index++)
        {
            watched[count].fd = preferenceFds[index];
            watched[count].events = POLLIN;
            watched[count].revents = 0;
            count++;
        }

        int timeout = NT_Timeout(window->dirty && !window->flipPending);
        int repeat = RepeatWait(window);

        if (repeat >= 0 && (timeout < 0 || repeat < timeout))
        {
            timeout = repeat;
        }

        if (poll(watched, (nfds_t)count, timeout) > 0)
        {
            if (cardIndex >= 0 && (watched[cardIndex].revents & POLLIN) != 0)
            {
                drmHandleEvent(window->card, &events);
            }

            if (inputIndex >= 0 && (watched[inputIndex].revents & POLLIN) != 0)
            {
                ReadInput(window);
            }
        }

        Drain(window);
        NW_PumpPreferences(&window->base);
    }

    return 0;
}

static void DRM_Destroy(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL)
    {
        return;
    }

    ReleaseInput(window);
    ReleaseScreen(window);
    GiveTerminalBack(window);

    if (window->wake >= 0)
    {
        close(window->wake);
    }

    free(window->clipboard);
    free(window);
}

static void DRM_SetTitle(NativeWindow* handle, const char* title)
{
    (void)handle;
    (void)title;
}

static void DRM_SetPixelsBuffer(NativeWindow* handle, void* buffer, int width, int height, int rowBytes)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL || buffer == NULL || width <= 0 || height <= 0)
    {
        return;
    }

    window->pixels = buffer;
    window->pixelsWidth = width;
    window->pixelsHeight = height;
    window->pixelsRowBytes = rowBytes;
}

static void DRM_Invalidate(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL)
    {
        return;
    }

    window->dirty = 1;

    uint64_t one = 1;

    if (write(window->wake, &one, sizeof(one)) != sizeof(one))
    {
        return;
    }
}

static void DRM_Close(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL)
    {
        return;
    }

    window->closed = 1;

    DRM_Invalidate(handle);
}

static unsigned int DRM_GetDpi(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    return window == NULL ? DEFAULT_DPI : window->dpi;
}

static int DRM_IsPresentable(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    return window != NULL && !window->closed;
}

static void DRM_SetCursor(NativeWindow* handle, int kind)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL || !window->hasCursor)
    {
        return;
    }

    int wasShown = window->cursorShown;

    if (window->cursorKind != kind)
    {
        window->cursorKind = kind;
        DrawArrow(window);
    }

    if (kind == IXEN_CURSOR_HIDDEN)
    {
        ShowCursor(window, 0);
    }
    else if (wasShown)
    {
        window->cursorShown = 0;
        ShowCursor(window, 1);
    }
}

static void DRM_SetCursorImage(NativeWindow* handle, const void* pixels, int width, int height,
    int hotspotX, int hotspotY)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL || !window->hasCursor || pixels == NULL || width <= 0 || height <= 0)
    {
        return;
    }

    int stride = (int)(window->cursor.pitch / 4);
    int rows = height < CURSOR_SIDE ? height : CURSOR_SIDE;
    int columns = width < CURSOR_SIDE ? width : CURSOR_SIDE;
    const uint32_t* source = pixels;
    uint32_t* target = (uint32_t*)window->cursor.data;

    memset(window->cursor.data, 0, window->cursor.size);

    for (int row = 0; row < rows; row++)
    {
        memcpy(target + row * stride, source + row * width, (size_t)columns * 4);
    }

    window->cursorKind = -1;
    window->cursorHotspotX = hotspotX < 0 ? 0 : (hotspotX >= columns ? columns - 1 : hotspotX);
    window->cursorHotspotY = hotspotY < 0 ? 0 : (hotspotY >= rows ? rows - 1 : hotspotY);

    if (window->cursorShown)
    {
        window->cursorShown = 0;
        ShowCursor(window, 1);
    }
}

static const char* DRM_GetClipboardText(NativeWindow* handle)
{
    DRMWindow* window = (DRMWindow*)handle;

    return window == NULL ? NULL : window->clipboard;
}

static void DRM_SetClipboardText(NativeWindow* handle, const char* text)
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window == NULL)
    {
        return;
    }

    free(window->clipboard);
    window->clipboard = text == NULL ? NULL : strdup(text);
}

static void DRM_RegisterPaintCallBack(NativeWindow* handle, void callBack(int, int))
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window != NULL)
    {
        window->paintCallBack = callBack;
        window->dirty = 1;
    }
}

static void DRM_RegisterPointerCallBack(NativeWindow* handle, void callBack(int, int, int, int, int))
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window != NULL)
    {
        window->pointerCallBack = callBack;
    }
}

static void DRM_RegisterKeyCallBack(NativeWindow* handle, void callBack(int, int, int, int))
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window != NULL)
    {
        window->keyCallBack = callBack;
    }
}

static void DRM_RegisterTextCallBack(NativeWindow* handle, void callBack(const char*))
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window != NULL)
    {
        window->textCallBack = callBack;
    }
}

static void DRM_RegisterWheelCallBack(NativeWindow* handle, void callBack(int, int, int, int, int))
{
    DRMWindow* window = (DRMWindow*)handle;

    if (window != NULL)
    {
        window->wheelCallBack = callBack;
    }
}

static void DRM_RegisterAccessibilityCallBack(NativeWindow* handle, int (*callBack)(int, int, const char*))
{
    (void)handle;
    (void)callBack;
}

static int DRM_AccessibilityIsActive(NativeWindow* handle)
{
    (void)handle;

    return 0;
}

static void DRM_AccessibilityUpdateNode(NativeWindow* handle, int identifier, int parent, int role,
    long long states, int actions, int x, int y, int width, int height,
    const char* name, const char* description, const char* value, const char* shortcut)
{
    (void)handle;
    (void)identifier;
    (void)parent;
    (void)role;
    (void)states;
    (void)actions;
    (void)x;
    (void)y;
    (void)width;
    (void)height;
    (void)name;
    (void)description;
    (void)value;
    (void)shortcut;
}

static void DRM_AccessibilityCommit(NativeWindow* handle, int root, const int* order, int count)
{
    (void)handle;
    (void)root;
    (void)order;
    (void)count;
}

static void DRM_AccessibilityNotify(NativeWindow* handle, int identifier, int kind, const char* text)
{
    (void)handle;
    (void)identifier;
    (void)kind;
    (void)text;
}

static void DRM_AccessibilityNotifyText(NativeWindow* handle, int identifier, int inserted, int offset,
    int length, const char* text)
{
    (void)handle;
    (void)identifier;
    (void)inserted;
    (void)offset;
    (void)length;
    (void)text;
}

static void DRM_SetIcon(NativeWindow* handle, const int* cardinals, int count)
{
    (void)handle;
    (void)cardinals;
    (void)count;
}

static void DRM_AccessibilityUpdateRange(NativeWindow* handle, int identifier, int hasRange, double minimum,
    double maximum, double value, double step)
{
    (void)handle;
    (void)identifier;
    (void)hasRange;
    (void)minimum;
    (void)maximum;
    (void)value;
    (void)step;
}

static void DRM_AccessibilityUpdateTable(NativeWindow* handle, int identifier, int rowCount, int columnCount,
    int rowIndex, int columnIndex)
{
    (void)handle;
    (void)identifier;
    (void)rowCount;
    (void)columnCount;
    (void)rowIndex;
    (void)columnIndex;
}

static void DRM_ParentHandle(NativeWindow* handle, char* buffer, int size)
{
    (void)handle;
    (void)size;

    buffer[0] = '\0';
}

static void DRM_SetAcceptsFiles(NativeWindow* handle, int accepts)
{
    (void)handle;
    (void)accepts;
}

static void DRM_RegisterDropCallBack(NativeWindow* handle, void (*callBack)(int, int, const char*))
{
    (void)handle;
    (void)callBack;
}

static void DRM_RegisterDragCallBack(NativeWindow* handle, int (*callBack)(int, int, int, const char*))
{
    (void)handle;
    (void)callBack;
}

static void DRM_SetState(NativeWindow* handle, int command)
{
    (void)handle;
    (void)command;
}

static int DRM_GetState(NativeWindow* handle)
{
    (void)handle;

    return IXEN_STATE_MAXIMIZED;
}

static int DRM_SetPlacement(NativeWindow* handle, int x, int y, int width, int height, int maximized)
{
    (void)handle;
    (void)x;
    (void)y;
    (void)width;
    (void)height;
    (void)maximized;

    return 0;
}

static int DRM_GetPlacement(NativeWindow* handle, int* values)
{
    (void)handle;
    (void)values;

    return 0;
}

const NativeBackend DRM_Backend =
{
    "DRM",
    DRM_Run,
    DRM_Destroy,
    DRM_SetTitle,
    DRM_SetPixelsBuffer,
    DRM_Invalidate,
    DRM_Close,
    DRM_GetDpi,
    DRM_IsPresentable,
    DRM_SetCursor,
    DRM_SetCursorImage,
    DRM_GetClipboardText,
    DRM_SetClipboardText,
    DRM_RegisterPaintCallBack,
    DRM_RegisterPointerCallBack,
    DRM_RegisterKeyCallBack,
    DRM_RegisterTextCallBack,
    DRM_RegisterWheelCallBack,
    DRM_RegisterAccessibilityCallBack,
    DRM_AccessibilityIsActive,
    DRM_AccessibilityUpdateNode,
    DRM_AccessibilityCommit,
    DRM_AccessibilityNotify,
    DRM_AccessibilityNotifyText,
    DRM_SetIcon,
    DRM_AccessibilityUpdateRange,
    DRM_AccessibilityUpdateTable,
    DRM_ParentHandle,
    DRM_SetAcceptsFiles,
    DRM_RegisterDropCallBack,
    DRM_RegisterDragCallBack,
    DRM_SetState,
    DRM_GetState,
    DRM_SetPlacement,
    DRM_GetPlacement
};
