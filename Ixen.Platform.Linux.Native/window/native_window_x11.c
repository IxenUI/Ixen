#include "native_window.h"
#include "native_backend.h"

#include "../accessibility/atspi.h"
#include "../transfer/uri_list.h"

#include <X11/Xlib.h>
#include <X11/Xutil.h>
#include <X11/Xatom.h>
#include <X11/Xresource.h>
#include <X11/XKBlib.h>
#include <X11/cursorfont.h>
#include <X11/Xcursor/Xcursor.h>

#include <locale.h>
#include <poll.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/eventfd.h>
#include <time.h>
#include <unistd.h>

#define KEYCODE_COUNT 256
#define CLIPBOARD_TIMEOUT_MS 200
#define PROPERTY_MAX_WORDS (1 << 20)
#define WHEEL_NOTCH 120
#define DEFAULT_DPI 96
#define TRANSFER_COUNT 8
#define INCR_CHUNK_BYTES (256 * 1024)
#define READ_CHUNK_WORDS (64 * 1024)

typedef struct X11Window X11Window;

typedef struct OutgoingTransfer
{
    Window requestor;
    Atom property;
    Atom target;
    char* data;
    size_t length;
    size_t offset;
} OutgoingTransfer;

static int IgnoreError(Display* display, XErrorEvent* error)
{
    (void)display;
    (void)error;

    return 0;
}

static void X11_Destroy(NativeWindow* handle);
static void X11_Invalidate(NativeWindow* handle);

struct X11Window
{
    NativeWindow base;

    Display* display;
    int screen;
    Window root;
    Window window;
    Colormap colormap;
    Visual* visual;
    GC gc;

    XImage* image;
    void* pixels;
    int pixelsWidth;
    int pixelsHeight;
    int pixelsRowBytes;

    XIM inputMethod;
    XIC inputContext;

    Atom wmDelete;
    Atom clipboard;
    Atom utf8;
    Atom text;
    Atom targets;
    Atom incoming;
    Atom resources;

    Atom xdndAware;
    Atom xdndEnter;
    Atom xdndPosition;
    Atom xdndStatus;
    Atom xdndLeave;
    Atom xdndDrop;
    Atom xdndFinished;
    Atom xdndSelection;
    Atom xdndTypeList;
    Atom xdndActionCopy;
    Atom uriList;
    Atom dropIncoming;
    Atom wmState;
    Atom wmMaximizedVert;
    Atom wmMaximizedHorz;
    Atom wmFullScreen;
    Atom wmHidden;
    Atom wmAbove;
    Atom activeWindow;
    int hiddenByApplication;
    Atom icccmState;
    int hasNormal;
    int normalX;
    int normalY;
    int normalWidth;
    int normalHeight;

    int acceptsFiles;
    Window dragSource;
    int dragOffersFiles;
    int dragX;
    int dragY;
    int dragFetching;
    int dragDropping;
    int dragAccepted;
    Time dragTime;
    char* dragPaths;

    int width;
    int height;
    int mapped;
    int closed;
    int dirty;
    int grabbed;
    int wake;
    unsigned int dpi;

    Cursor cursors[CURSOR_COUNT];
    Cursor owned;

    char* clipboardText;
    char* incomingText;
    size_t incomingLength;
    Atom incr;
    OutgoingTransfer transfers[TRANSFER_COUNT];

    unsigned char down[KEYCODE_COUNT];

    void (*paintCallBack)(int, int);
    void (*pointerCallBack)(int, int, int, int, int);
    void (*keyCallBack)(int, int, int, int);
    void (*textCallBack)(const char*);
    void (*wheelCallBack)(int, int, int, int, int);
    void (*dropCallBack)(int, int, const char*);
    int (*dragCallBack)(int, int, int, const char*);

    AtspiBridge* accessibility;
};

static const unsigned int CURSOR_SHAPES[CURSOR_COUNT] =
{
    XC_left_ptr, XC_hand2, XC_xterm, XC_watch, XC_crosshair, XC_sb_h_double_arrow,
    XC_sb_v_double_arrow, XC_bottom_left_corner, XC_bottom_right_corner, XC_fleur,
    XC_pirate, XC_question_arrow, XC_watch, 0, XC_left_ptr, XC_pirate
};

static int Modifiers(unsigned int state)
{
    int result = 0;

    if ((state & ShiftMask) != 0)
    {
        result |= IXEN_MOD_SHIFT;
    }

    if ((state & ControlMask) != 0)
    {
        result |= IXEN_MOD_CONTROL;
    }

    if ((state & Mod1Mask) != 0)
    {
        result |= IXEN_MOD_ALT;
    }

    if ((state & Mod4Mask) != 0)
    {
        result |= IXEN_MOD_META;
    }

    return result;
}

static int ButtonOf(unsigned int button)
{
    switch (button)
    {
        case Button1: return IXEN_BUTTON_LEFT;
        case Button2: return IXEN_BUTTON_MIDDLE;
        case Button3: return IXEN_BUTTON_RIGHT;
        default: return IXEN_BUTTON_NONE;
    }
}

static unsigned int ReadDpi(X11Window* window)
{
    Atom type = None;
    int format = 0;
    unsigned long count = 0;
    unsigned long remaining = 0;
    unsigned char* data = NULL;
    unsigned int dpi = 0;

    if (XGetWindowProperty(window->display, window->root, window->resources, 0, PROPERTY_MAX_WORDS,
            False, XA_STRING, &type, &format, &count, &remaining, &data) == Success
        && data != NULL)
    {
        XrmDatabase database = XrmGetStringDatabase((const char*)data);

        if (database != NULL)
        {
            char* kind = NULL;
            XrmValue value;

            if (XrmGetResource(database, "Xft.dpi", "Xft.Dpi", &kind, &value) && value.addr != NULL)
            {
                double read = atof(value.addr);

                if (read >= 24 && read <= 960)
                {
                    dpi = (unsigned int)(read + 0.5);
                }
            }

            XrmDestroyDatabase(database);
        }

        XFree(data);
    }

    if (dpi != 0)
    {
        return dpi;
    }

    const char* scale = getenv("GDK_SCALE");

    if (scale == NULL)
    {
        scale = getenv("QT_SCALE_FACTOR");
    }

    if (scale != NULL)
    {
        double factor = atof(scale);

        if (factor >= 0.5 && factor <= 10)
        {
            return (unsigned int)(DEFAULT_DPI * factor + 0.5);
        }
    }

    return DEFAULT_DPI;
}

static void SyncOrigin(X11Window* window)
{
    if (window->accessibility == NULL)
    {
        return;
    }

    int x = 0;
    int y = 0;
    Window child = 0;

    if (XTranslateCoordinates(window->display, window->window, window->root, 0, 0, &x, &y, &child))
    {
        Atspi_SetOrigin(window->accessibility, x, y);
    }
}

static int X11_GetState(NativeWindow* handle);

static void RememberNormal(X11Window* window)
{
    if (!window->mapped || (X11_GetState((NativeWindow*)window) & (IXEN_STATE_MAXIMIZED | IXEN_STATE_MINIMIZED | IXEN_STATE_FULL_SCREEN)) != 0)
    {
        return;
    }

    int x = 0;
    int y = 0;
    Window child = 0;

    if (!XTranslateCoordinates(window->display, window->window, window->root, 0, 0, &x, &y, &child))
    {
        return;
    }

    window->hasNormal = 1;
    window->normalX = x;
    window->normalY = y;
    window->normalWidth = window->width;
    window->normalHeight = window->height;
}

static void ApplyTitle(X11Window* window, const char* title)
{
    if (title == NULL)
    {
        title = "";
    }

    Atom name = XInternAtom(window->display, "_NET_WM_NAME", False);

    Atspi_SetTitle(window->accessibility, title);

    XStoreName(window->display, window->window, title);
    XChangeProperty(window->display, window->window, name, window->utf8, 8, PropModeReplace,
        (const unsigned char*)title, (int)strlen(title));
}

NativeWindow* X11_Create(const char* title, int width, int height)
{
    XInitThreads();
    setlocale(LC_CTYPE, "");
    XSetLocaleModifiers("");

    Display* display = XOpenDisplay(NULL);

    if (display == NULL)
    {
        fprintf(stderr, "Ixen: no X display was reachable. Set DISPLAY to one.\n");
        return NULL;
    }

    XSetErrorHandler(IgnoreError);

    int screen = DefaultScreen(display);
    XVisualInfo visual;

    if (!XMatchVisualInfo(display, screen, 24, TrueColor, &visual))
    {
        fprintf(stderr, "Ixen: this X display offers no 24-bit TrueColor visual, and Ixen blits "
            "32-bit BGRA into one.\n");
        XCloseDisplay(display);
        return NULL;
    }

    X11Window* window = calloc(1, sizeof(X11Window));

    if (window == NULL)
    {
        XCloseDisplay(display);
        return NULL;
    }

    window->display = display;
    window->screen = screen;
    window->root = RootWindow(display, screen);
    window->visual = visual.visual;
    window->width = width;
    window->height = height;
    window->wake = eventfd(0, EFD_NONBLOCK | EFD_CLOEXEC);
    window->colormap = XCreateColormap(display, window->root, visual.visual, AllocNone);

    XSetWindowAttributes attributes;

    memset(&attributes, 0, sizeof(attributes));

    attributes.colormap = window->colormap;
    attributes.border_pixel = 0;
    attributes.background_pixmap = None;
    attributes.event_mask = ExposureMask | StructureNotifyMask | KeyPressMask | KeyReleaseMask
        | ButtonPressMask | ButtonReleaseMask | PointerMotionMask | EnterWindowMask
        | LeaveWindowMask | FocusChangeMask | PropertyChangeMask;

    window->window = XCreateWindow(display, window->root, 0, 0, width, height, 0, 24, InputOutput,
        visual.visual, CWColormap | CWBorderPixel | CWBackPixmap | CWEventMask, &attributes);

    if (window->window == 0)
    {
        X11_Destroy(&window->base);
        return NULL;
    }

    window->utf8 = XInternAtom(display, "UTF8_STRING", False);
    window->clipboard = XInternAtom(display, "CLIPBOARD", False);
    window->targets = XInternAtom(display, "TARGETS", False);
    window->text = XInternAtom(display, "TEXT", False);
    window->incoming = XInternAtom(display, "IXEN_CLIPBOARD", False);
    window->incr = XInternAtom(display, "INCR", False);
    window->resources = XInternAtom(display, "RESOURCE_MANAGER", False);
    window->wmDelete = XInternAtom(display, "WM_DELETE_WINDOW", False);
    window->xdndAware = XInternAtom(display, "XdndAware", False);
    window->xdndEnter = XInternAtom(display, "XdndEnter", False);
    window->xdndPosition = XInternAtom(display, "XdndPosition", False);
    window->xdndStatus = XInternAtom(display, "XdndStatus", False);
    window->xdndLeave = XInternAtom(display, "XdndLeave", False);
    window->xdndDrop = XInternAtom(display, "XdndDrop", False);
    window->xdndFinished = XInternAtom(display, "XdndFinished", False);
    window->xdndSelection = XInternAtom(display, "XdndSelection", False);
    window->xdndTypeList = XInternAtom(display, "XdndTypeList", False);
    window->xdndActionCopy = XInternAtom(display, "XdndActionCopy", False);
    window->uriList = XInternAtom(display, "text/uri-list", False);
    window->dropIncoming = XInternAtom(display, "IXEN_DROP", False);
    window->wmState = XInternAtom(display, "_NET_WM_STATE", False);
    window->wmMaximizedVert = XInternAtom(display, "_NET_WM_STATE_MAXIMIZED_VERT", False);
    window->wmMaximizedHorz = XInternAtom(display, "_NET_WM_STATE_MAXIMIZED_HORZ", False);
    window->wmFullScreen = XInternAtom(display, "_NET_WM_STATE_FULLSCREEN", False);
    window->wmHidden = XInternAtom(display, "_NET_WM_STATE_HIDDEN", False);
    window->wmAbove = XInternAtom(display, "_NET_WM_STATE_ABOVE", False);
    window->activeWindow = XInternAtom(display, "_NET_ACTIVE_WINDOW", False);
    window->icccmState = XInternAtom(display, "WM_STATE", False);

    XSetWMProtocols(display, window->window, &window->wmDelete, 1);
    XSelectInput(display, window->root, PropertyChangeMask);

    XClassHint hint;

    hint.res_name = (char*)"ixen";
    hint.res_class = (char*)"Ixen";

    XSetClassHint(display, window->window, &hint);

    ApplyTitle(window, title);

    window->gc = XCreateGC(display, window->window, 0, NULL);
    window->dpi = ReadDpi(window);

    XkbSetDetectableAutoRepeat(display, True, NULL);

    window->accessibility = Atspi_Create();

    Atspi_SetTitle(window->accessibility, title);

    window->inputMethod = XOpenIM(display, NULL, NULL, NULL);

    if (window->inputMethod != NULL)
    {
        window->inputContext = XCreateIC(window->inputMethod, XNInputStyle,
            XIMPreeditNothing | XIMStatusNothing, XNClientWindow, window->window, (void*)NULL);
    }

    if (window->inputContext != NULL)
    {
        XSetICFocus(window->inputContext);
    }

    window->base.backend = &X11_Backend;

    return &window->base;
}

static void X11_SetTitle(NativeWindow* handle, const char* title)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return;
    }

    ApplyTitle(window, title);
}

static void X11_SetPixelsBuffer(NativeWindow* handle, void* buffer, int width, int height, int rowBytes)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || buffer == NULL || width <= 0 || height <= 0)
    {
        return;
    }

    if (window->image != NULL && (window->pixels != buffer || window->pixelsWidth != width
        || window->pixelsHeight != height || window->pixelsRowBytes != rowBytes))
    {
        window->image->data = NULL;
        XDestroyImage(window->image);
        window->image = NULL;
    }

    window->pixels = buffer;
    window->pixelsWidth = width;
    window->pixelsHeight = height;
    window->pixelsRowBytes = rowBytes;

    if (window->image == NULL)
    {
        window->image = XCreateImage(window->display, window->visual, 24, ZPixmap, 0, (char*)buffer,
            width, height, 32, rowBytes);

        if (window->image != NULL)
        {
            window->image->byte_order = LSBFirst;
        }
    }
}

static void Blit(X11Window* window)
{
    if (window->image == NULL)
    {
        return;
    }

    int width = window->pixelsWidth < window->width ? window->pixelsWidth : window->width;
    int height = window->pixelsHeight < window->height ? window->pixelsHeight : window->height;

    XPutImage(window->display, window->window, window->gc, window->image, 0, 0, 0, 0, width, height);
}

static void Paint(X11Window* window)
{
    if (window->paintCallBack == NULL || window->width <= 0 || window->height <= 0)
    {
        return;
    }

    window->paintCallBack(window->width, window->height);

    Blit(window);
}

static void X11_Invalidate(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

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

static void X11_Close(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return;
    }

    window->closed = 1;

    X11_Invalidate(&window->base);
}

static unsigned int X11_GetDpi(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    return window == NULL ? DEFAULT_DPI : window->dpi;
}

static int X11_IsPresentable(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    return window != NULL && window->mapped ? 1 : 0;
}

static Cursor HiddenCursor(X11Window* window)
{
    char bits[8];
    XColor colour;

    memset(bits, 0, sizeof(bits));
    memset(&colour, 0, sizeof(colour));

    Pixmap pixmap = XCreateBitmapFromData(window->display, window->window, bits, 1, 1);
    Cursor cursor = XCreatePixmapCursor(window->display, pixmap, pixmap, &colour, &colour, 0, 0);

    XFreePixmap(window->display, pixmap);

    return cursor;
}

static Cursor CursorOf(X11Window* window, int kind)
{
    if (kind < 0 || kind >= CURSOR_COUNT)
    {
        kind = IXEN_CURSOR_DEFAULT;
    }

    if (window->cursors[kind] != 0)
    {
        return window->cursors[kind];
    }

    Cursor cursor = 0;

    if (kind == IXEN_CURSOR_HIDDEN)
    {
        cursor = HiddenCursor(window);
    }
    else
    {
        cursor = XcursorLibraryLoadCursor(window->display, CURSOR_NAMES[kind]);

        if (cursor == 0)
        {
            cursor = XCreateFontCursor(window->display, CURSOR_SHAPES[kind]);
        }
    }

    window->cursors[kind] = cursor;

    return cursor;
}

static void ApplyCursor(X11Window* window, Cursor cursor)
{
    if (cursor == 0)
    {
        return;
    }

    XDefineCursor(window->display, window->window, cursor);
    XFlush(window->display);
}

static void X11_SetCursor(NativeWindow* handle, int kind)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return;
    }

    if (window->owned != 0)
    {
        XFreeCursor(window->display, window->owned);
        window->owned = 0;
    }

    ApplyCursor(window, CursorOf(window, kind));
}

static void X11_SetCursorImage(NativeWindow* handle, const void* pixels, int width, int height,
    int hotspotX, int hotspotY)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || pixels == NULL || width <= 0 || height <= 0)
    {
        return;
    }

    XcursorImage* image = XcursorImageCreate(width, height);

    if (image == NULL)
    {
        return;
    }

    image->xhot = hotspotX < 0 ? 0 : (hotspotX >= width ? width - 1 : hotspotX);
    image->yhot = hotspotY < 0 ? 0 : (hotspotY >= height ? height - 1 : hotspotY);

    memcpy(image->pixels, pixels, (size_t)width * (size_t)height * 4);

    Cursor cursor = XcursorImageLoadCursor(window->display, image);

    XcursorImageDestroy(image);

    if (cursor == 0)
    {
        return;
    }

    if (window->owned != 0)
    {
        XFreeCursor(window->display, window->owned);
    }

    window->owned = cursor;

    ApplyCursor(window, cursor);
}

static void ForgetIncoming(X11Window* window)
{
    free(window->incomingText);
    window->incomingText = NULL;
    window->incomingLength = 0;
}

static int AppendIncoming(X11Window* window, const unsigned char* data, size_t length)
{
    char* grown = realloc(window->incomingText, window->incomingLength + length + 1);

    if (grown == NULL)
    {
        ForgetIncoming(window);
        return 0;
    }

    memcpy(grown + window->incomingLength, data, length);
    window->incomingLength += length;
    grown[window->incomingLength] = 0;
    window->incomingText = grown;

    return 1;
}

static long ReadIncoming(X11Window* window, Atom* typeOut)
{
    long offset = 0;
    long total = 0;
    unsigned long remaining = 0;

    *typeOut = None;

    do
    {
        Atom type = None;
        int format = 0;
        unsigned long count = 0;
        unsigned char* data = NULL;

        if (XGetWindowProperty(window->display, window->window, window->incoming, offset,
                READ_CHUNK_WORDS, False, AnyPropertyType, &type, &format, &count, &remaining, &data)
            != Success)
        {
            return -1;
        }

        *typeOut = type;

        if (data != NULL && format == 8 && count > 0 && type != window->incr)
        {
            if (!AppendIncoming(window, data, count))
            {
                XFree(data);
                return -1;
            }

            total += (long)count;
        }

        if (data != NULL)
        {
            XFree(data);
        }

        if (format != 8 || type == window->incr)
        {
            break;
        }

        offset += (long)(count / 4);
    }
    while (remaining > 0);

    XDeleteProperty(window->display, window->window, window->incoming);
    XFlush(window->display);

    return total;
}

static int ReadSelection(X11Window* window, XSelectionEvent* selection)
{
    if (selection->property == None)
    {
        return 0;
    }

    Atom type = None;

    if (ReadIncoming(window, &type) < 0)
    {
        return 0;
    }

    if (type == window->incr)
    {
        ForgetIncoming(window);
        return 1;
    }

    return 0;
}

static Bool IsIncomingChunk(Display* display, XEvent* event, XPointer argument)
{
    X11Window* window = (X11Window*)argument;

    (void)display;

    return event->type == PropertyNotify && event->xproperty.window == window->window
        && event->xproperty.atom == window->incoming && event->xproperty.state == PropertyNewValue;
}

static void EndTransfer(X11Window* window, OutgoingTransfer* transfer);

static OutgoingTransfer* FreeTransfer(X11Window* window, Window requestor, Atom property)
{
    OutgoingTransfer* slot = NULL;

    for (int i = 0; i < TRANSFER_COUNT; i++)
    {
        OutgoingTransfer* transfer = &window->transfers[i];

        if (transfer->data != NULL && transfer->requestor == requestor && transfer->property == property)
        {
            EndTransfer(window, transfer);
            return transfer;
        }

        if (transfer->data == NULL && slot == NULL)
        {
            slot = transfer;
        }
    }

    if (slot == NULL)
    {
        slot = &window->transfers[0];
        EndTransfer(window, slot);
    }

    return slot;
}

static int StartTransfer(X11Window* window, XSelectionRequestEvent* request, Atom property)
{
    OutgoingTransfer* transfer = FreeTransfer(window, request->requestor, property);
    size_t length = strlen(window->clipboardText);

    transfer->data = malloc(length);

    if (transfer->data == NULL)
    {
        return 0;
    }

    memcpy(transfer->data, window->clipboardText, length);
    transfer->length = length;
    transfer->offset = 0;
    transfer->requestor = request->requestor;
    transfer->property = property;
    transfer->target = request->target;

    long announced = (long)length;

    XSelectInput(window->display, request->requestor, PropertyChangeMask);
    XChangeProperty(window->display, request->requestor, property, window->incr, 32,
        PropModeReplace, (unsigned char*)&announced, 1);

    return 1;
}

static void EndTransfer(X11Window* window, OutgoingTransfer* transfer)
{
    if (transfer->data == NULL)
    {
        return;
    }

    free(transfer->data);
    transfer->data = NULL;

    XSelectInput(window->display, transfer->requestor, NoEventMask);
}

static void ContinueTransfer(X11Window* window, XPropertyEvent* event)
{
    if (event->state != PropertyDelete)
    {
        return;
    }

    for (int i = 0; i < TRANSFER_COUNT; i++)
    {
        OutgoingTransfer* transfer = &window->transfers[i];

        if (transfer->data == NULL || transfer->requestor != event->window
            || transfer->property != event->atom)
        {
            continue;
        }

        size_t left = transfer->length - transfer->offset;
        size_t chunk = left < INCR_CHUNK_BYTES ? left : INCR_CHUNK_BYTES;

        XChangeProperty(window->display, transfer->requestor, transfer->property, transfer->target, 8,
            PropModeReplace, (unsigned char*)transfer->data + transfer->offset, (int)chunk);

        transfer->offset += chunk;

        if (chunk == 0)
        {
            EndTransfer(window, transfer);
        }

        XFlush(window->display);

        return;
    }
}

static void AnswerSelection(X11Window* window, XSelectionRequestEvent* request)
{
    XSelectionEvent answer;

    memset(&answer, 0, sizeof(answer));

    answer.type = SelectionNotify;
    answer.display = request->display;
    answer.requestor = request->requestor;
    answer.selection = request->selection;
    answer.target = request->target;
    answer.time = request->time;
    answer.property = None;

    Atom property = request->property == None ? request->target : request->property;

    if (window->clipboardText != NULL)
    {
        if (request->target == window->targets)
        {
            Atom offered[3];

            offered[0] = window->targets;
            offered[1] = window->utf8;
            offered[2] = XA_STRING;

            XChangeProperty(window->display, request->requestor, property, XA_ATOM, 32,
                PropModeReplace, (unsigned char*)offered, 3);

            answer.property = property;
        }
        else if (request->target == window->utf8 || request->target == XA_STRING
            || request->target == window->text)
        {
            size_t length = strlen(window->clipboardText);

            if (length > INCR_CHUNK_BYTES)
            {
                if (StartTransfer(window, request, property))
                {
                    answer.property = property;
                }
            }
            else
            {
                XChangeProperty(window->display, request->requestor, property, request->target, 8,
                    PropModeReplace, (unsigned char*)window->clipboardText, (int)length);

                answer.property = property;
            }
        }
    }

    XSendEvent(window->display, request->requestor, False, 0, (XEvent*)&answer);
    XFlush(window->display);
}

static Bool IsClipboardNotify(Display* display, XEvent* event, XPointer argument)
{
    X11Window* window = (X11Window*)argument;

    (void)display;

    return event->type == SelectionNotify && event->xselection.requestor == window->window
        && event->xselection.selection == window->clipboard;
}

static const char* X11_GetClipboardText(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return NULL;
    }

    if (window->clipboardText != NULL
        && XGetSelectionOwner(window->display, window->clipboard) == window->window)
    {
        return window->clipboardText;
    }

    ForgetIncoming(window);

    XConvertSelection(window->display, window->clipboard, window->utf8, window->incoming,
        window->window, CurrentTime);
    XFlush(window->display);

    long long deadline = NT_Now() + CLIPBOARD_TIMEOUT_MS;
    int incremental = 0;

    while (NT_Now() < deadline)
    {
        XEvent event;

        if (!incremental && XCheckIfEvent(window->display, &event, IsClipboardNotify, (XPointer)window))
        {
            if (!ReadSelection(window, &event.xselection))
            {
                return window->incomingText;
            }

            incremental = 1;
            deadline = NT_Now() + CLIPBOARD_TIMEOUT_MS;
            continue;
        }

        if (incremental && XCheckIfEvent(window->display, &event, IsIncomingChunk, (XPointer)window))
        {
            Atom type = None;
            long read = ReadIncoming(window, &type);

            if (read < 0)
            {
                ForgetIncoming(window);
                return NULL;
            }

            if (type == None)
            {
                continue;
            }

            if (read == 0)
            {
                if (window->incomingText == NULL)
                {
                    AppendIncoming(window, (const unsigned char*)"", 0);
                }

                return window->incomingText;
            }

            deadline = NT_Now() + CLIPBOARD_TIMEOUT_MS;
            continue;
        }

        if (XCheckTypedWindowEvent(window->display, window->window, SelectionRequest, &event))
        {
            AnswerSelection(window, &event.xselectionrequest);
            continue;
        }

        struct pollfd waiting;

        waiting.fd = ConnectionNumber(window->display);
        waiting.events = POLLIN;
        waiting.revents = 0;

        poll(&waiting, 1, 10);
    }

    ForgetIncoming(window);

    return NULL;
}

static void X11_SetClipboardText(NativeWindow* handle, const char* text)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return;
    }

    free(window->clipboardText);
    window->clipboardText = NULL;

    if (text != NULL)
    {
        size_t length = strlen(text);

        window->clipboardText = malloc(length + 1);

        if (window->clipboardText != NULL)
        {
            memcpy(window->clipboardText, text, length + 1);
        }
    }

    XSetSelectionOwner(window->display, window->clipboard, window->window, CurrentTime);
    XFlush(window->display);
}

static void Drain(X11Window* window)
{
    uint64_t count = 0;

    while (read(window->wake, &count, sizeof(count)) == sizeof(count))
    {
    }
}

static int LookupLatin1(XKeyEvent* key, char* buffer, int capacity)
{
    char raw[8];
    KeySym symbol = 0;
    int length = XLookupString(key, raw, sizeof(raw), &symbol, NULL);
    int written = 0;

    for (int index = 0; index < length && written + 2 < capacity; index++)
    {
        unsigned char value = (unsigned char)raw[index];

        if (value < 0x80)
        {
            buffer[written++] = (char)value;
        }
        else
        {
            buffer[written++] = (char)(0xC0 | (value >> 6));
            buffer[written++] = (char)(0x80 | (value & 0x3F));
        }
    }

    return written;
}

static void SendText(X11Window* window, XKeyEvent* key)
{
    if (window->textCallBack == NULL)
    {
        return;
    }

    char buffer[64];
    Status status = 0;
    int length;

    if (window->inputContext != NULL)
    {
        length = Xutf8LookupString(window->inputContext, key, buffer, sizeof(buffer) - 1, NULL,
            &status);

        if (status != XLookupChars && status != XLookupBoth)
        {
            return;
        }
    }
    else
    {
        length = LookupLatin1(key, buffer, sizeof(buffer) - 1);
    }

    if (length <= 0)
    {
        return;
    }

    buffer[length] = 0;

    window->textCallBack(buffer);
}

static int IsNamed(KeySym symbol)
{
    return (symbol >= 0x30 && symbol <= 0x39)
        || (symbol >= 0x41 && symbol <= 0x5A)
        || (symbol >= 0x61 && symbol <= 0x7A)
        || symbol == 0x20
        || (symbol >= 0xFE00 && symbol <= 0xFFFF);
}

static int KeySymOf(XKeyEvent* key)
{
    KeySym symbol = XLookupKeysym(key, 0);

    if (IsNamed(symbol))
    {
        return (int)symbol;
    }

    KeySym shifted = XLookupKeysym(key, 1);

    if (shifted >= 0x30 && shifted <= 0x39)
    {
        return (int)shifted;
    }

    return symbol > 0xFFFF ? 0 : (int)symbol;
}

static void SendKey(X11Window* window, XKeyEvent* key, int kind, int repeat)
{
    if (window->keyCallBack == NULL)
    {
        return;
    }

    window->keyCallBack(kind, KeySymOf(key), Modifiers(key->state), repeat);
}

static void SendPointer(X11Window* window, int kind, int x, int y, int button, int modifiers)
{
    if (window->pointerCallBack != NULL)
    {
        window->pointerCallBack(kind, x, y, button, modifiers);
    }
}

static void Ungrab(X11Window* window)
{
    if (!window->grabbed)
    {
        return;
    }

    window->grabbed = 0;

    XUngrabPointer(window->display, CurrentTime);
}

static void Wheel(X11Window* window, XButtonEvent* button)
{
    if (window->wheelCallBack == NULL)
    {
        return;
    }

    int deltaX = 0;
    int deltaY = 0;

    switch (button->button)
    {
        case 4: deltaY = WHEEL_NOTCH; break;
        case 5: deltaY = -WHEEL_NOTCH; break;
        case 6: deltaX = -WHEEL_NOTCH; break;
        case 7: deltaX = WHEEL_NOTCH; break;
        default: return;
    }

    window->wheelCallBack(button->x, button->y, deltaX, deltaY, Modifiers(button->state));
}

static void SendDnd(X11Window* window, Atom type, long first, long second, long third)
{
    XEvent message;

    memset(&message, 0, sizeof(message));

    message.xclient.type = ClientMessage;
    message.xclient.display = window->display;
    message.xclient.window = window->dragSource;
    message.xclient.message_type = type;
    message.xclient.format = 32;
    message.xclient.data.l[0] = (long)window->window;
    message.xclient.data.l[1] = first;
    message.xclient.data.l[2] = second;
    message.xclient.data.l[3] = 0;
    message.xclient.data.l[4] = third;

    XSendEvent(window->display, window->dragSource, False, NoEventMask, &message);
    XFlush(window->display);
}

static void SendStatus(X11Window* window)
{
    SendDnd(window, window->xdndStatus, (window->dragAccepted ? 1 : 0) | 2, 0,
        window->dragAccepted ? (long)window->xdndActionCopy : (long)None);
}

static void ForgetDrag(X11Window* window)
{
    window->dragSource = None;
    window->dragOffersFiles = 0;
    window->dragFetching = 0;
    window->dragDropping = 0;
    window->dragAccepted = 0;

    free(window->dragPaths);
    window->dragPaths = NULL;
}

static int OffersFiles(X11Window* window, XClientMessageEvent* enter)
{
    if ((enter->data.l[1] & 1) == 0)
    {
        for (int index = 2; index <= 4; index++)
        {
            if ((Atom)enter->data.l[index] == window->uriList)
            {
                return 1;
            }
        }

        return 0;
    }

    Atom type = None;
    int format = 0;
    unsigned long count = 0;
    unsigned long remaining = 0;
    unsigned char* data = NULL;
    int found = 0;

    if (XGetWindowProperty(window->display, (Window)enter->data.l[0], window->xdndTypeList, 0, 1024,
            False, XA_ATOM, &type, &format, &count, &remaining, &data) == Success && data != NULL)
    {
        Atom* types = (Atom*)data;

        for (unsigned long index = 0; index < count; index++)
        {
            if (types[index] == window->uriList)
            {
                found = 1;
            }
        }
    }

    if (data != NULL)
    {
        XFree(data);
    }

    return found;
}

static void FetchDragData(X11Window* window)
{
    if (window->dragFetching)
    {
        return;
    }

    window->dragFetching = 1;

    XConvertSelection(window->display, window->xdndSelection, window->uriList, window->dropIncoming,
        window->window, window->dragTime);
    XFlush(window->display);
}

static void OfferDrag(X11Window* window)
{
    window->dragAccepted = window->dragCallBack != NULL && window->dragPaths != NULL
        && window->dragCallBack(IXEN_DRAG_OVER, window->dragX, window->dragY, window->dragPaths) != 0;

    SendStatus(window);
}

static void FinishDrop(X11Window* window)
{
    int delivered = window->dragPaths != NULL && window->dropCallBack != NULL;

    if (delivered)
    {
        window->dropCallBack(window->dragX, window->dragY, window->dragPaths);
    }

    int accepted = delivered && window->dragAccepted;

    SendDnd(window, window->xdndFinished, accepted ? 1 : 0,
        accepted ? (long)window->xdndActionCopy : (long)None, 0);
    ForgetDrag(window);
}

static void DndMessage(X11Window* window, XClientMessageEvent* message)
{
    Atom type = message->message_type;
    Window source = (Window)message->data.l[0];

    if (type == window->xdndEnter)
    {
        ForgetDrag(window);

        if (!window->acceptsFiles)
        {
            return;
        }

        window->dragSource = source;
        window->dragOffersFiles = OffersFiles(window, message);
        return;
    }

    if (window->dragSource == None || source != window->dragSource)
    {
        return;
    }

    if (type == window->xdndPosition)
    {
        int rootX = (int)((message->data.l[2] >> 16) & 0xFFFF);
        int rootY = (int)(message->data.l[2] & 0xFFFF);
        Window child = None;

        XTranslateCoordinates(window->display, window->root, window->window, rootX, rootY,
            &window->dragX, &window->dragY, &child);

        window->dragTime = (Time)message->data.l[3];

        if (!window->dragOffersFiles)
        {
            window->dragAccepted = 0;
            SendStatus(window);
            return;
        }

        if (window->dragPaths == NULL)
        {
            FetchDragData(window);
            window->dragAccepted = 0;
            SendStatus(window);
            return;
        }

        OfferDrag(window);
        return;
    }

    if (type == window->xdndLeave)
    {
        if (window->dragCallBack != NULL && window->dragPaths != NULL)
        {
            window->dragCallBack(IXEN_DRAG_LEAVE, 0, 0, "");
        }

        ForgetDrag(window);
        return;
    }

    if (type == window->xdndDrop)
    {
        window->dragTime = (Time)message->data.l[2];

        if (window->dragPaths != NULL || !window->dragOffersFiles)
        {
            FinishDrop(window);
            return;
        }

        window->dragDropping = 1;
        FetchDragData(window);
    }
}

static void DropData(X11Window* window, XSelectionEvent* selection)
{
    window->dragFetching = 0;

    if (window->dragSource == None)
    {
        return;
    }

    if (selection->property != None)
    {
        Atom type = None;
        int format = 0;
        unsigned long count = 0;
        unsigned long remaining = 0;
        unsigned char* data = NULL;

        if (XGetWindowProperty(window->display, window->window, window->dropIncoming, 0,
                PROPERTY_MAX_WORDS, True, AnyPropertyType, &type, &format, &count, &remaining, &data)
            == Success && data != NULL)
        {
            if (format == 8 && count > 0)
            {
                char* list = malloc(count + 1);

                if (list != NULL)
                {
                    memcpy(list, data, count);
                    list[count] = '\0';

                    free(window->dragPaths);
                    window->dragPaths = UriList_ToPaths(list);
                    free(list);
                }
            }

            XFree(data);
        }
    }

    if (window->dragDropping)
    {
        FinishDrop(window);
        return;
    }

    if (window->dragPaths == NULL)
    {
        window->dragOffersFiles = 0;
    }

    OfferDrag(window);
}

static void Dispatch(X11Window* window, XEvent* event)
{
    switch (event->type)
    {
        case Expose:
            if (event->xexpose.count == 0)
            {
                window->dirty = 1;
            }
            break;

        case ConfigureNotify:
            if (event->xconfigure.width != window->width
                || event->xconfigure.height != window->height)
            {
                window->width = event->xconfigure.width;
                window->height = event->xconfigure.height;
                window->dirty = 1;
            }

            SyncOrigin(window);
            RememberNormal(window);
            break;

        case MapNotify:
            window->mapped = 1;
            window->dirty = 1;
            RememberNormal(window);
            break;

        case UnmapNotify:
            window->mapped = 0;
            window->dirty = 1;
            break;

        case ClientMessage:
            if ((Atom)event->xclient.data.l[0] == window->wmDelete)
            {
                if (NW_AllowsClose(&window->base))
                {
                    window->closed = 1;
                }

                break;
            }

            DndMessage(window, &event->xclient);
            break;

        case SelectionNotify:
            if (event->xselection.selection == window->xdndSelection)
            {
                DropData(window, &event->xselection);
            }
            break;

        case PropertyNotify:
            if (event->xproperty.window == window->root
                && event->xproperty.atom == window->resources)
            {
                window->dpi = ReadDpi(window);
                window->dirty = 1;
            }
            else if (event->xproperty.window == window->window
                && (event->xproperty.atom == window->wmState || event->xproperty.atom == window->icccmState))
            {
                window->dirty = 1;
            }
            else if (event->xproperty.window != window->window)
            {
                ContinueTransfer(window, &event->xproperty);
            }
            break;

        case MotionNotify:
            SendPointer(window, IXEN_POINTER_MOVE, event->xmotion.x, event->xmotion.y,
                IXEN_BUTTON_NONE, Modifiers(event->xmotion.state));
            break;

        case EnterNotify:
            SendPointer(window, IXEN_POINTER_MOVE, event->xcrossing.x, event->xcrossing.y,
                IXEN_BUTTON_NONE, Modifiers(event->xcrossing.state));
            break;

        case LeaveNotify:
            SendPointer(window, IXEN_POINTER_LEAVE, event->xcrossing.x, event->xcrossing.y,
                IXEN_BUTTON_NONE, Modifiers(event->xcrossing.state));
            break;

        case ButtonPress:
            if (event->xbutton.button >= 4 && event->xbutton.button <= 7)
            {
                Wheel(window, &event->xbutton);
                break;
            }

            if (!window->grabbed)
            {
                window->grabbed = XGrabPointer(window->display, window->window, False,
                    ButtonPressMask | ButtonReleaseMask | PointerMotionMask, GrabModeAsync,
                    GrabModeAsync, None, None, event->xbutton.time) == GrabSuccess;
            }

            SendPointer(window, IXEN_POINTER_DOWN, event->xbutton.x, event->xbutton.y,
                ButtonOf(event->xbutton.button), Modifiers(event->xbutton.state));
            break;

        case ButtonRelease:
            if (event->xbutton.button >= 4 && event->xbutton.button <= 7)
            {
                break;
            }

            SendPointer(window, IXEN_POINTER_UP, event->xbutton.x, event->xbutton.y,
                ButtonOf(event->xbutton.button), Modifiers(event->xbutton.state));

            Ungrab(window);
            break;

        case FocusIn:
            if (window->inputContext != NULL)
            {
                XSetICFocus(window->inputContext);
            }
            break;

        case FocusOut:
            if (window->inputContext != NULL)
            {
                XUnsetICFocus(window->inputContext);
            }

            if (window->grabbed)
            {
                Ungrab(window);
                SendPointer(window, IXEN_POINTER_CAPTURELOST, 0, 0, IXEN_BUTTON_NONE, 0);
            }
            break;

        case KeyPress:
        {
            int code = event->xkey.keycode & 0xFF;
            int repeat = window->down[code];

            window->down[code] = 1;

            SendKey(window, &event->xkey, IXEN_KEY_DOWN, repeat);
            SendText(window, &event->xkey);
            break;
        }

        case KeyRelease:
        {
            int code = event->xkey.keycode & 0xFF;

            window->down[code] = 0;

            SendKey(window, &event->xkey, IXEN_KEY_UP, 0);
            break;
        }

        case SelectionRequest:
            AnswerSelection(window, &event->xselectionrequest);
            break;

        case SelectionClear:
            free(window->clipboardText);
            window->clipboardText = NULL;
            break;
    }
}

static int X11_Run(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return 1;
    }

    XMapWindow(window->display, window->window);
    XFlush(window->display);

    struct pollfd watched[2 + ATSPI_MAX_FDS + NW_PREFERENCE_MAX_FDS];

    watched[0].fd = ConnectionNumber(window->display);
    watched[0].events = POLLIN;
    watched[1].fd = window->wake;
    watched[1].events = POLLIN;

    while (!window->closed)
    {
        while (!window->closed && XPending(window->display) > 0)
        {
            XEvent event;

            XNextEvent(window->display, &event);

            if (XFilterEvent(&event, None))
            {
                continue;
            }

            Dispatch(window, &event);
        }

        if (window->closed)
        {
            break;
        }

        NT_Fire(&window->closed);
        Atspi_Pump(window->accessibility);

        if (window->dirty)
        {
            window->dirty = 0;

            Paint(window);
        }

        if (window->closed)
        {
            break;
        }

        XFlush(window->display);

        if (XPending(window->display) > 0)
        {
            continue;
        }

        int fds[ATSPI_MAX_FDS];
        int count = 2 + Atspi_Fds(window->accessibility, fds, ATSPI_MAX_FDS);
        for (int index = 2; index < count; index++)
        {
            watched[index].fd = fds[index - 2];
            watched[index].events = POLLIN;
        }

        int preferenceFds[NW_PREFERENCE_MAX_FDS];
        int preferences = NW_PreferenceFds(preferenceFds, NW_PREFERENCE_MAX_FDS);

        for (int index = 0; index < preferences; index++)
        {
            watched[count].fd = preferenceFds[index];
            watched[count].events = POLLIN;
            count++;
        }

        for (int index = 0; index < count; index++)
        {
            watched[index].revents = 0;
        }

        poll(watched, (nfds_t)count, NT_Timeout(window->dirty));

        Drain(window);
        Atspi_Pump(window->accessibility);
        NW_PumpPreferences(&window->base);
    }

    return 0;
}

static void X11_Destroy(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL)
    {
        return;
    }

    Atspi_Destroy(window->accessibility);

    window->accessibility = NULL;

    if (window->image != NULL)
    {
        window->image->data = NULL;
        XDestroyImage(window->image);
        window->image = NULL;
    }

    for (int index = 0; index < CURSOR_COUNT; index++)
    {
        if (window->cursors[index] != 0)
        {
            XFreeCursor(window->display, window->cursors[index]);
            window->cursors[index] = 0;
        }
    }

    if (window->owned != 0)
    {
        XFreeCursor(window->display, window->owned);
        window->owned = 0;
    }

    if (window->inputContext != NULL)
    {
        XDestroyIC(window->inputContext);
        window->inputContext = NULL;
    }

    if (window->inputMethod != NULL)
    {
        XCloseIM(window->inputMethod);
        window->inputMethod = NULL;
    }

    if (window->gc != NULL)
    {
        XFreeGC(window->display, window->gc);
        window->gc = NULL;
    }

    if (window->window != 0)
    {
        XDestroyWindow(window->display, window->window);
        window->window = 0;
    }

    if (window->colormap != 0)
    {
        XFreeColormap(window->display, window->colormap);
        window->colormap = 0;
    }

    if (window->wake >= 0)
    {
        close(window->wake);
        window->wake = -1;
    }

    free(window->clipboardText);
    free(window->incomingText);
    free(window->dragPaths);

    for (int i = 0; i < TRANSFER_COUNT; i++)
    {
        free(window->transfers[i].data);
    }

    XCloseDisplay(window->display);

    free(window);
}

static void X11_RegisterPaintCallBack(NativeWindow* handle, void callBack(int, int))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->paintCallBack = callBack;
    }
}

static void X11_RegisterPointerCallBack(NativeWindow* handle, void callBack(int, int, int, int, int))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->pointerCallBack = callBack;
    }
}

static void X11_RegisterKeyCallBack(NativeWindow* handle, void callBack(int, int, int, int))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->keyCallBack = callBack;
    }
}

static void X11_RegisterTextCallBack(NativeWindow* handle, void callBack(const char*))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->textCallBack = callBack;
    }
}

static void X11_RegisterWheelCallBack(NativeWindow* handle, void callBack(int, int, int, int, int))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->wheelCallBack = callBack;
    }
}

static void X11_RegisterAccessibilityCallBack(NativeWindow* handle, int callBack(int, int, const char*))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_RegisterCallBack(window->accessibility, callBack);
    }
}

static int X11_AccessibilityIsActive(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    return window == NULL ? 0 : Atspi_IsActive(window->accessibility);
}

static void X11_AccessibilityUpdateNode(NativeWindow* handle, int identifier, int parent, int role,
    long long states, int actions, int x, int y, int width, int height,
    const char* name, const char* description, const char* value, const char* shortcut)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_UpdateNode(window->accessibility, identifier, parent, role, states, actions,
            x, y, width, height, name, description, value, shortcut);
    }
}

static void X11_AccessibilityCommit(NativeWindow* handle, int root, const int* order, int count)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        SyncOrigin(window);
        Atspi_Commit(window->accessibility, root, order, count);
    }
}

static void X11_AccessibilityNotify(NativeWindow* handle, int identifier, int kind, const char* text)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_Notify(window->accessibility, identifier, kind, text);
    }
}

static void X11_AccessibilityUpdateRange(NativeWindow* handle, int identifier, int hasRange, double minimum,
    double maximum, double value, double step)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_UpdateRange(window->accessibility, identifier, hasRange, minimum, maximum, value, step);
    }
}

static void X11_AccessibilityUpdateTable(NativeWindow* handle, int identifier, int rowCount, int columnCount,
    int rowIndex, int columnIndex)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_UpdateTable(window->accessibility, identifier, rowCount, columnCount, rowIndex, columnIndex);
    }
}

static void X11_SetIcon(NativeWindow* handle, const int* cardinals, int count)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || cardinals == NULL || count <= 0)
    {
        return;
    }

    unsigned long* data = malloc(sizeof(unsigned long) * (size_t)count);

    if (data == NULL)
    {
        return;
    }

    for (int index = 0; index < count; index++)
    {
        data[index] = (unsigned long)(unsigned int)cardinals[index];
    }

    Atom icon = XInternAtom(window->display, "_NET_WM_ICON", False);

    XChangeProperty(window->display, window->window, icon, XA_CARDINAL, 32, PropModeReplace,
        (const unsigned char*)data, count);
    XFlush(window->display);

    free(data);
}

static void X11_SetAcceptsFiles(NativeWindow* handle, int accepts)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->acceptsFiles == (accepts != 0))
    {
        return;
    }

    window->acceptsFiles = accepts != 0;

    if (window->acceptsFiles)
    {
        Atom version = 5;

        XChangeProperty(window->display, window->window, window->xdndAware, XA_ATOM, 32, PropModeReplace,
            (const unsigned char*)&version, 1);
    }
    else
    {
        XDeleteProperty(window->display, window->window, window->xdndAware);
    }

    XFlush(window->display);
}

static void X11_RegisterDropCallBack(NativeWindow* handle, void (*callBack)(int, int, const char*))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->dropCallBack = callBack;
    }
}

static void X11_RegisterDragCallBack(NativeWindow* handle, int (*callBack)(int, int, int, const char*))
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        window->dragCallBack = callBack;
    }
}

static void SendWmState(X11Window* window, long action, Atom first, Atom second)
{
    XEvent message;

    memset(&message, 0, sizeof(message));
    message.xclient.type = ClientMessage;
    message.xclient.window = window->window;
    message.xclient.message_type = window->wmState;
    message.xclient.format = 32;
    message.xclient.data.l[0] = action;
    message.xclient.data.l[1] = (long)first;
    message.xclient.data.l[2] = (long)second;
    message.xclient.data.l[3] = 1;

    XSendEvent(window->display, window->root, False,
        SubstructureRedirectMask | SubstructureNotifyMask, &message);
}

static void Activate(X11Window* window)
{
    XEvent message;

    memset(&message, 0, sizeof(message));
    message.xclient.type = ClientMessage;
    message.xclient.window = window->window;
    message.xclient.message_type = window->activeWindow;
    message.xclient.format = 32;
    message.xclient.data.l[0] = 1;
    message.xclient.data.l[1] = CurrentTime;

    XSendEvent(window->display, window->root, False,
        SubstructureRedirectMask | SubstructureNotifyMask, &message);
}

static void X11_SetState(NativeWindow* handle, int command)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->window == 0)
    {
        return;
    }

    switch (command)
    {
        case IXEN_WINDOW_MINIMIZE:
            XIconifyWindow(window->display, window->window, window->screen);
            break;

        case IXEN_WINDOW_MAXIMIZE:
            SendWmState(window, 1, window->wmMaximizedVert, window->wmMaximizedHorz);
            break;

        case IXEN_WINDOW_RESTORE:
            if (!window->mapped)
            {
                XMapWindow(window->display, window->window);
                Activate(window);
            }
            else
            {
                SendWmState(window, 0, window->wmMaximizedVert, window->wmMaximizedHorz);
            }
            break;

        case IXEN_WINDOW_HIDE:
            window->hiddenByApplication = 1;
            XWithdrawWindow(window->display, window->window, window->screen);
            break;

        case IXEN_WINDOW_SHOW:
            window->hiddenByApplication = 0;
            XMapRaised(window->display, window->window);
            Activate(window);
            break;

        case IXEN_WINDOW_TOPMOST:
            SendWmState(window, 1, window->wmAbove, 0);
            break;

        case IXEN_WINDOW_NOT_TOPMOST:
            SendWmState(window, 0, window->wmAbove, 0);
            break;

        case IXEN_WINDOW_FULL_SCREEN:
            RememberNormal(window);
            SendWmState(window, 1, window->wmFullScreen, 0);
            break;

        case IXEN_WINDOW_NOT_FULL_SCREEN:
            SendWmState(window, 0, window->wmFullScreen, 0);
            break;

        default:
            return;
    }

    XFlush(window->display);
}

static int X11_GetState(NativeWindow* handle)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->window == 0)
    {
        return 0;
    }

    int state = window->hiddenByApplication ? IXEN_STATE_HIDDEN : 0;
    Atom type = None;
    int format = 0;
    unsigned long count = 0;
    unsigned long remaining = 0;
    unsigned char* data = NULL;

    if (XGetWindowProperty(window->display, window->window, window->icccmState, 0, 2, False,
            window->icccmState, &type, &format, &count, &remaining, &data) == Success && data != NULL)
    {
        if (count > 0 && format == 32 && ((long*)data)[0] == IconicState && !window->hiddenByApplication)
        {
            state |= IXEN_STATE_MINIMIZED;
        }

        XFree(data);
        data = NULL;
    }

    if (XGetWindowProperty(window->display, window->window, window->wmState, 0, 64, False, XA_ATOM,
            &type, &format, &count, &remaining, &data) != Success || data == NULL)
    {
        return state;
    }

    Atom* atoms = (Atom*)data;
    int vertical = 0;
    int horizontal = 0;

    for (unsigned long index = 0; index < count; index++)
    {
        if (atoms[index] == window->wmMaximizedVert)
        {
            vertical = 1;
        }
        else if (atoms[index] == window->wmMaximizedHorz)
        {
            horizontal = 1;
        }
        else if (atoms[index] == window->wmHidden)
        {
            state |= IXEN_STATE_MINIMIZED;
        }
        else if (atoms[index] == window->wmAbove)
        {
            state |= IXEN_STATE_TOPMOST;
        }
        else if (atoms[index] == window->wmFullScreen)
        {
            state |= IXEN_STATE_FULL_SCREEN;
        }
    }

    XFree(data);

    if (vertical && horizontal)
    {
        state |= IXEN_STATE_MAXIMIZED;
    }

    return state;
}

static int X11_SetPlacement(NativeWindow* handle, int x, int y, int width, int height, int maximized)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->window == 0)
    {
        return 0;
    }

    int applied = 0;

    if (width > 0 && height > 0)
    {
        int screenWidth = DisplayWidth(window->display, window->screen);
        int screenHeight = DisplayHeight(window->display, window->screen);

        if (x < screenWidth && y < screenHeight && x + width > 0 && y + height > 0)
        {
            XSizeHints* hints = XAllocSizeHints();

            if (hints != NULL)
            {
                hints->flags = USPosition | USSize | PWinGravity;
                hints->x = x;
                hints->y = y;
                hints->width = width;
                hints->height = height;
                hints->win_gravity = StaticGravity;

                XSetWMNormalHints(window->display, window->window, hints);
                XFree(hints);
            }

            XMoveResizeWindow(window->display, window->window, x, y, (unsigned int)width, (unsigned int)height);

            window->width = width;
            window->height = height;
            window->hasNormal = 1;
            window->normalX = x;
            window->normalY = y;
            window->normalWidth = width;
            window->normalHeight = height;
            applied = 1;
        }
    }

    if (maximized)
    {
        Atom states[2] = { window->wmMaximizedVert, window->wmMaximizedHorz };

        if (window->mapped)
        {
            SendWmState(window, 1, states[0], states[1]);
        }
        else
        {
            XChangeProperty(window->display, window->window, window->wmState, XA_ATOM, 32, PropModeReplace,
                (unsigned char*)states, 2);
        }
    }

    XFlush(window->display);

    return applied;
}

static int X11_GetPlacement(NativeWindow* handle, int* values)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->window == 0)
    {
        return 0;
    }

    RememberNormal(window);

    if (!window->hasNormal)
    {
        return 0;
    }

    values[0] = window->normalX;
    values[1] = window->normalY;
    values[2] = window->normalWidth;
    values[3] = window->normalHeight;
    values[4] = (X11_GetState(handle) & IXEN_STATE_MAXIMIZED) != 0 ? 1 : 0;

    return 1;
}

static void X11_ParentHandle(NativeWindow* handle, char* buffer, int size)
{
    X11Window* window = (X11Window*)handle;

    if (window == NULL || window->window == 0)
    {
        buffer[0] = '\0';
        return;
    }

    snprintf(buffer, (size_t)size, "x11:%lx", (unsigned long)window->window);
}

static void X11_AccessibilityNotifyText(NativeWindow* handle, int identifier, int inserted, int offset,
    int length, const char* text)
{
    X11Window* window = (X11Window*)handle;

    if (window != NULL)
    {
        Atspi_NotifyText(window->accessibility, identifier, inserted, offset, length, text);
    }
}

const NativeBackend X11_Backend =
{
    "X11",
    X11_Run,
    X11_Destroy,
    X11_SetTitle,
    X11_SetPixelsBuffer,
    X11_Invalidate,
    X11_Close,
    X11_GetDpi,
    X11_IsPresentable,
    X11_SetCursor,
    X11_SetCursorImage,
    X11_GetClipboardText,
    X11_SetClipboardText,
    X11_RegisterPaintCallBack,
    X11_RegisterPointerCallBack,
    X11_RegisterKeyCallBack,
    X11_RegisterTextCallBack,
    X11_RegisterWheelCallBack,
    X11_RegisterAccessibilityCallBack,
    X11_AccessibilityIsActive,
    X11_AccessibilityUpdateNode,
    X11_AccessibilityCommit,
    X11_AccessibilityNotify,
    X11_AccessibilityNotifyText,
    X11_SetIcon,
    X11_AccessibilityUpdateRange,
    X11_AccessibilityUpdateTable,
    X11_ParentHandle,
    X11_SetAcceptsFiles,
    X11_RegisterDropCallBack,
    X11_RegisterDragCallBack,
    X11_SetState,
    X11_GetState,
    X11_SetPlacement,
    X11_GetPlacement
};
