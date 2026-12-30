#!/bin/bash
set -e

cd "$(dirname "$0")"

CONFIG="Release"
DRM=0
DESKTOP=1

while [ $# -gt 0 ]; do
    case "$1" in
        --debug) CONFIG="Debug"; shift ;;
        --drm) DRM=1; shift ;;
        --no-desktop) DESKTOP=0; DRM=1; shift ;;
        --help)
            echo "build-linux-native.sh [--debug] [--drm] [--no-desktop]"
            echo
            echo "  --debug       -O0 -g instead of -O2"
            echo "  --drm         adds the DRM/KMS backend (a screen with no desktop) and libixen-drmshare.so"
            echo "  --no-desktop  the DRM/KMS backend only, without X11 and Wayland: libixen-screen.so,"
            echo "                which the managed side loads when no desktop session is there"
            echo
            echo "It needs gcc or clang plus the development packages:"
            echo "  libx11-dev libxcursor-dev libdbus-1-dev libwayland-dev"
            echo "  libwayland-bin wayland-protocols libxkbcommon-dev"
            echo "and for --drm: libdrm-dev libinput-dev libudev-dev"
            exit 0
            ;;
        *) echo "unknown flag: $1"; exit 2 ;;
    esac
done

COMPILER=""

for candidate in gcc clang cc; do
    if command -v "$candidate" > /dev/null; then
        COMPILER="$candidate"
        break
    fi
done

if [ -z "$COMPILER" ]; then
    echo "no C compiler on the PATH. Install gcc or clang."
    exit 2
fi

PACKAGES="dbus-1 xkbcommon"

if [ "$DESKTOP" = "1" ]; then
    PACKAGES="$PACKAGES x11 xcursor wayland-client wayland-cursor"
fi

if [ "$DRM" = "1" ]; then
    PACKAGES="$PACKAGES libdrm libinput libudev"
fi

if ! pkg-config --exists $PACKAGES; then
    echo "the development packages are missing. On Debian or Ubuntu:"
    if [ "$DESKTOP" = "1" ]; then
        echo "  sudo apt install libx11-dev libxcursor-dev libwayland-dev wayland-protocols"
    fi
    echo "  sudo apt install libdbus-1-dev libxkbcommon-dev"
    if [ "$DRM" = "1" ]; then
        echo "  sudo apt install libdrm-dev libinput-dev libudev-dev"
    fi
    exit 2
fi

GENERATED="bin/generated"
SOURCES="window/native_window.c"
FLAGS="-std=gnu11 -fPIC -fvisibility=hidden -Wall -Wextra -shared"

if [ "$DESKTOP" = "1" ]; then
    if ! command -v wayland-scanner > /dev/null; then
        echo "wayland-scanner is missing. On Debian or Ubuntu:"
        echo "  sudo apt install libwayland-bin wayland-protocols"
        exit 2
    fi

    PROTOCOLS="$(pkg-config --variable=pkgdatadir wayland-protocols)"
    XDG_SHELL="$PROTOCOLS/stable/xdg-shell/xdg-shell.xml"

    if [ ! -f "$XDG_SHELL" ]; then
        echo "xdg-shell.xml was not found under $PROTOCOLS. Install wayland-protocols."
        exit 2
    fi

    mkdir -p "$GENERATED"
    wayland-scanner client-header "$XDG_SHELL" "$GENERATED/xdg-shell-client-protocol.h"
    wayland-scanner private-code "$XDG_SHELL" "$GENERATED/xdg-shell-protocol.c"

    SOURCES="$SOURCES window/native_window_x11.c window/native_window_wayland.c window/wayland_decor.c $GENERATED/xdg-shell-protocol.c accessibility/atspi.c"
    FLAGS="$FLAGS -I$GENERATED"
else
    FLAGS="$FLAGS -DIXEN_NO_DESKTOP"
fi

if [ "$DRM" = "1" ]; then
    SOURCES="$SOURCES window/native_window_drm.c"
    FLAGS="$FLAGS -DIXEN_DRM"
fi

if [ "$CONFIG" = "Debug" ]; then
    FLAGS="$FLAGS -O0 -g"
else
    FLAGS="$FLAGS -O2"
fi

SOURCES="$SOURCES preferences/portal.c dialogs/file_chooser.c transfer/uri_list.c notifications/notify.c api/window_api.c"
LIBS="$(pkg-config --cflags --libs $PACKAGES) -ldl"
LIBRARY="bin/libixen.so"

if [ "$DESKTOP" = "0" ]; then
    LIBRARY="bin/libixen-screen.so"
fi

mkdir -p bin

echo "building with $COMPILER"

$COMPILER $FLAGS -o "$LIBRARY" $SOURCES $LIBS

echo
echo "$LIBRARY"
file "$LIBRARY"

echo
echo "the exports the managed side asks for:"
nm -D --defined-only "$LIBRARY" | grep " T WA_" | sed 's/.* T /  /' | sort

if [ "$DRM" = "1" ]; then
    $COMPILER -std=gnu11 -fPIC -fvisibility=hidden -Wall -Wextra -shared $([ "$CONFIG" = "Debug" ] && echo "-O0 -g" || echo "-O2") \
        -o bin/libixen-drmshare.so drmshare/drm_share.c -ldl -lpthread

    echo
    echo "bin/libixen-drmshare.so (LD_PRELOAD it to lend the screen to a video player in the same process)"
fi
