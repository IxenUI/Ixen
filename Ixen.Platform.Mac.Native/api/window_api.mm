#import "window_api.h"

NativeWindow* WA_CreateWindow(const char* title, int width, int height)
{
    return CreateNativeWindow(title, width, height);
}

int WA_ShowWindow(NativeWindow* window)
{
    return RunNativeWindow(window);
}

void WA_DestroyWindow(NativeWindow* window)
{
    ReleaseNativeWindow(window);
}

void WA_CloseWindow(NativeWindow* window)
{
    CloseNativeWindow(window);
}

void WA_SetApplicationIcon(const void* bytes, int length)
{
    SetApplicationIcon(bytes, length);
}

void WA_SetWindowTitle(NativeWindow* window, const char* title)
{
    SetNativeWindowTitle(window, title);
}

int WA_IsWindowFullScreen(NativeWindow* window)
{
    return IsNativeWindowFullScreen(window);
}

void WA_SetWindowFullScreen(NativeWindow* window, int fullScreen)
{
    SetNativeWindowFullScreen(window, fullScreen);
}

int WA_CreateMetal(NativeWindow* window, void** device, void** queue)
{
    return CreateNativeWindowMetal(window, device, queue);
}

void* WA_NextDrawable(NativeWindow* window, int width, int height)
{
    return NextNativeWindowDrawable(window, width, height);
}

void WA_PresentDrawable(NativeWindow* window)
{
    PresentNativeWindowDrawable(window);
}

void* WA_GetWindowFrame(NativeWindow* window, int* rowBytes)
{
    return GetNativeWindowFrame(window, rowBytes);
}

void WA_InvalidateWindow(NativeWindow* window)
{
    InvalidateNativeWindow(window);
}

unsigned int WA_GetWindowDpi(NativeWindow* window)
{
    return GetNativeWindowDpi(window);
}

int WA_IsWindowPresentable(NativeWindow* window)
{
    return IsNativeWindowPresentable(window);
}

void WA_SetWindowCursor(NativeWindow* window, int kind)
{
    SetNativeWindowCursor(window, kind);
}

void WA_SetWindowCursorImage(NativeWindow* window, const void* bytes, int length,
    int hotspotX, int hotspotY)
{
    SetNativeWindowCursorImage(window, bytes, length, hotspotX, hotspotY);
}

void WA_SetWindowAcceptsFiles(NativeWindow* window, int accepts)
{
    SetNativeWindowAcceptsFiles(window, accepts);
}

void WA_RegisterPaintCallBack(NativeWindow* window, void callBack(int, int))
{
    if (window != nullptr)
    {
        window->paintCallBack = callBack;
    }
}

void WA_RegisterPointerCallBack(NativeWindow* window, void callBack(int, int, int, int))
{
    if (window != nullptr)
    {
        window->pointerCallBack = callBack;
    }
}

void WA_RegisterKeyCallBack(NativeWindow* window, void callBack(int, int, int, int))
{
    if (window != nullptr)
    {
        window->keyCallBack = callBack;
    }
}

void WA_RegisterImeCallBack(NativeWindow* window, void callBack(int, const char*, int))
{
    if (window != nullptr)
    {
        window->imeCallBack = callBack;
    }
}

void WA_RegisterWheelCallBack(NativeWindow* window, void callBack(int, int, int, int, int))
{
    if (window != nullptr)
    {
        window->wheelCallBack = callBack;
    }
}

void WA_RegisterDropCallBack(NativeWindow* window, void callBack(int, int, const char*))
{
    if (window != nullptr)
    {
        window->dropCallBack = callBack;
    }
}

void WA_RegisterSuspendCallBack(NativeWindow* window, void callBack())
{
    if (window != nullptr)
    {
        window->suspendCallBack = callBack;
    }
}

void WA_RegisterDragCallBack(NativeWindow* window, int callBack(int, int, int, const char*))
{
    if (window != nullptr)
    {
        window->dragCallBack = callBack;
    }
}

void WA_RegisterPreferencesCallBack(NativeWindow* window, void callBack())
{
    if (window != nullptr)
    {
        window->preferencesCallBack = callBack;
    }
}

void WA_RegisterCloseCallBack(NativeWindow* window, int callBack())
{
    if (window != nullptr)
    {
        window->closeCallBack = callBack;
    }
}

void WA_SetTextInputRect(NativeWindow* window, int has, float x, float y, float width, float height)
{
    SetNativeWindowTextRect(window, has, x, y, width, height);
}

void WA_GetSystemColors(int* colors, int count)
{
    GetSystemColors(colors, count);
}

const char* WA_GetClipboardText()
{
    return GetPasteboardText();
}

void WA_SetClipboardText(const char* text)
{
    SetPasteboardText(text);
}

long WA_Schedule(int delayMilliseconds, int repeat, void callBack(long))
{
    return ScheduleCallBack(delayMilliseconds, repeat, callBack);
}

void WA_Cancel(long identifier)
{
    CancelCallBack(identifier);
}

int WA_PrefersReducedMotion()
{
    return PrefersReducedMotion();
}

int WA_PrefersHighContrast()
{
    return PrefersHighContrast();
}

void WA_RegisterAccessibilityCallBack(NativeWindow* window, int callBack(int, int, const char*))
{
    if (window != nullptr)
    {
        window->accessibilityCallBack = callBack;
    }
}

int WA_AccessibilityIsActive(NativeWindow* window)
{
    return IsAccessibilityActive(window);
}

void WA_AccessibilityUpdateNode(NativeWindow* window, int identifier, int parent, const char* role,
    int states, int actions, int toggle, int x, int y, int width, int height,
    const char* name, const char* value, const char* help)
{
    UpdateAccessibilityNode(window, identifier, parent, role, states, actions, toggle,
        x, y, width, height, name, value, help);
}

void WA_AccessibilityCommit(NativeWindow* window, int root, const int* order, int count)
{
    CommitAccessibility(window, root, order, count);
}

void WA_AccessibilityNotify(NativeWindow* window, int identifier, int kind, const char* text)
{
    NotifyAccessibility(window, identifier, kind, text);
}
