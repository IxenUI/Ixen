#include "window_api.h"

#include <stdlib.h>

NativeWindow* WA_CreateWindow(const char* title, int width, int height)
{
    return NW_Create(title, width, height);
}

const char* WA_GetWindowBackend(NativeWindow* window)
{
    return NW_Backend(window);
}

int WA_ShowWindow(NativeWindow* window)
{
    return NW_Run(window);
}

void WA_DestroyWindow(NativeWindow* window)
{
    NW_Destroy(window);
}

void WA_SetWindowTitle(NativeWindow* window, const char* title)
{
    NW_SetTitle(window, title);
}

void WA_SetWindowPixelsBuffer(NativeWindow* window, void* buffer, int width, int height, int rowBytes)
{
    NW_SetPixelsBuffer(window, buffer, width, height, rowBytes);
}

void WA_InvalidateWindow(NativeWindow* window)
{
    NW_Invalidate(window);
}

void WA_CloseWindow(NativeWindow* window)
{
    NW_Close(window);
}

unsigned int WA_GetWindowDpi(NativeWindow* window)
{
    return NW_GetDpi(window);
}

int WA_IsWindowPresentable(NativeWindow* window)
{
    return NW_IsPresentable(window);
}

void WA_SetWindowCursor(NativeWindow* window, int kind)
{
    NW_SetCursor(window, kind);
}

void WA_SetWindowCursorImage(NativeWindow* window, const void* pixels, int width, int height, int hotspotX, int hotspotY)
{
    NW_SetCursorImage(window, pixels, width, height, hotspotX, hotspotY);
}

void WA_SetWindowIcon(NativeWindow* window, const int* cardinals, int count)
{
    NW_SetIcon(window, cardinals, count);
}

int WA_PickFiles(NativeWindow* window, int kind, const char* title, const char* filters, const char* startFolder, const char* suggestedName, char** result)
{
    return NW_PickFiles(window, kind, title, filters, startFolder, suggestedName, result);
}

void WA_FreePicked(char* result)
{
    free(result);
}

void WA_SetWindowAcceptsFiles(NativeWindow* window, int accepts)
{
    NW_SetAcceptsFiles(window, accepts);
}

void WA_SetWindowState(NativeWindow* window, int command)
{
    NW_SetWindowState(window, command);
}

int WA_GetWindowState(NativeWindow* window)
{
    return NW_GetWindowState(window);
}

int WA_SetWindowPlacement(NativeWindow* window, int x, int y, int width, int height, int maximized)
{
    return NW_SetWindowPlacement(window, x, y, width, height, maximized);
}

int WA_GetWindowPlacement(NativeWindow* window, int* values)
{
    return NW_GetWindowPlacement(window, values);
}

int WA_Notify(const char* application, const char* title, const char* message)
{
    return NW_Notify(application, title, message);
}

void WA_RegisterDropCallBack(NativeWindow* window, void callBack(int, int, const char*))
{
    NW_RegisterDropCallBack(window, callBack);
}

void WA_RegisterDragCallBack(NativeWindow* window, int callBack(int, int, int, const char*))
{
    NW_RegisterDragCallBack(window, callBack);
}

void WA_AccessibilityUpdateRange(NativeWindow* window, int identifier, int hasRange, double minimum,
    double maximum, double value, double step)
{
    NW_AccessibilityUpdateRange(window, identifier, hasRange, minimum, maximum, value, step);
}

void WA_AccessibilityUpdateTable(NativeWindow* window, int identifier, int rowCount, int columnCount,
    int rowIndex, int columnIndex)
{
    NW_AccessibilityUpdateTable(window, identifier, rowCount, columnCount, rowIndex, columnIndex);
}

void WA_RegisterPaintCallBack(NativeWindow* window, void callBack(int, int))
{
    NW_RegisterPaintCallBack(window, callBack);
}

void WA_RegisterPointerCallBack(NativeWindow* window, void callBack(int, int, int, int, int))
{
    NW_RegisterPointerCallBack(window, callBack);
}

void WA_RegisterKeyCallBack(NativeWindow* window, void callBack(int, int, int, int))
{
    NW_RegisterKeyCallBack(window, callBack);
}

void WA_RegisterTextCallBack(NativeWindow* window, void callBack(const char*))
{
    NW_RegisterTextCallBack(window, callBack);
}

void WA_RegisterWheelCallBack(NativeWindow* window, void callBack(int, int, int, int, int))
{
    NW_RegisterWheelCallBack(window, callBack);
}

const char* WA_GetClipboardText(NativeWindow* window)
{
    return NW_GetClipboardText(window);
}

void WA_SetClipboardText(NativeWindow* window, const char* text)
{
    NW_SetClipboardText(window, text);
}

long WA_Schedule(int delayMilliseconds, int repeat, void callBack(long))
{
    return NW_Schedule(delayMilliseconds, repeat, callBack);
}

void WA_Cancel(long identifier)
{
    NW_Cancel(identifier);
}

int WA_PrefersReducedMotion(void)
{
    return NW_PrefersReducedMotion();
}

int WA_PrefersHighContrast(void)
{
    return NW_PrefersHighContrast();
}

int WA_TextScale(void)
{
    return NW_TextScale();
}

void WA_RegisterPreferencesCallBack(NativeWindow* window, void callBack(void))
{
    NW_RegisterPreferencesCallBack(window, callBack);
}

void WA_RegisterCloseCallBack(NativeWindow* window, int callBack(void))
{
    NW_RegisterCloseCallBack(window, callBack);
}

void WA_RegisterAccessibilityCallBack(NativeWindow* window, int callBack(int, int, const char*))
{
    NW_RegisterAccessibilityCallBack(window, callBack);
}

int WA_AccessibilityIsActive(NativeWindow* window)
{
    return NW_AccessibilityIsActive(window);
}

void WA_AccessibilityUpdateNode(NativeWindow* window, int identifier, int parent, int role,
    long long states, int actions, int x, int y, int width, int height,
    const char* name, const char* description, const char* value, const char* shortcut)
{
    NW_AccessibilityUpdateNode(window, identifier, parent, role, states, actions,
        x, y, width, height, name, description, value, shortcut);
}

void WA_AccessibilityCommit(NativeWindow* window, int root, const int* order, int count)
{
    NW_AccessibilityCommit(window, root, order, count);
}

void WA_AccessibilityNotify(NativeWindow* window, int identifier, int kind, const char* text)
{
    NW_AccessibilityNotify(window, identifier, kind, text);
}

void WA_AccessibilityNotifyText(NativeWindow* window, int identifier, int inserted, int offset, int length,
    const char* text)
{
    NW_AccessibilityNotifyText(window, identifier, inserted, offset, length, text);
}
