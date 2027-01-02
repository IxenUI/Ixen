#ifndef IXEN_WAYLAND_DECOR_H
#define IXEN_WAYLAND_DECOR_H

#include <stdbool.h>

struct wl_display;
struct wl_surface;
struct wl_output;
struct libdecor;
struct libdecor_frame;
struct libdecor_state;
struct libdecor_configuration;

#define DECOR_STATE_ACTIVE 1
#define DECOR_STATE_MAXIMIZED 2
#define DECOR_STATE_FULL_SCREEN 4

#define DECOR_RESERVED 10

typedef struct DecorInterface
{
    void (*error)(struct libdecor* context, int error, const char* message);
    void (*reserved[DECOR_RESERVED])(void);
} DecorInterface;

typedef struct DecorFrameInterface
{
    void (*configure)(struct libdecor_frame* frame, struct libdecor_configuration* configuration, void* data);
    void (*close)(struct libdecor_frame* frame, void* data);
    void (*commit)(struct libdecor_frame* frame, void* data);
    void (*dismissPopup)(struct libdecor_frame* frame, const char* seat, void* data);
    void (*reserved[DECOR_RESERVED])(void);
} DecorFrameInterface;

typedef struct Decor
{
    struct libdecor* (*create)(struct wl_display* display, const DecorInterface* iface);
    void (*unref)(struct libdecor* context);
    int (*dispatch)(struct libdecor* context, int timeout);
    struct libdecor_frame* (*decorate)(struct libdecor* context, struct wl_surface* surface,
        const DecorFrameInterface* iface, void* data);
    void (*frameUnref)(struct libdecor_frame* frame);
    void (*setTitle)(struct libdecor_frame* frame, const char* title);
    void (*setAppId)(struct libdecor_frame* frame, const char* id);
    void (*setMinContentSize)(struct libdecor_frame* frame, int width, int height);
    void (*map)(struct libdecor_frame* frame);
    void (*commit)(struct libdecor_frame* frame, struct libdecor_state* state,
        struct libdecor_configuration* configuration);
    void (*setMaximized)(struct libdecor_frame* frame);
    void (*unsetMaximized)(struct libdecor_frame* frame);
    void (*setFullScreen)(struct libdecor_frame* frame, struct wl_output* output);
    void (*unsetFullScreen)(struct libdecor_frame* frame);
    void (*setMinimized)(struct libdecor_frame* frame);
    struct libdecor_state* (*stateNew)(int width, int height);
    void (*stateFree)(struct libdecor_state* state);
    bool (*contentSize)(struct libdecor_configuration* configuration, struct libdecor_frame* frame,
        int* width, int* height);
    bool (*windowState)(struct libdecor_configuration* configuration, int* state);
} Decor;

const Decor* Decor_Load(void);

#endif
