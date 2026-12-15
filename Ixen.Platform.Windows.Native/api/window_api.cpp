#include "window_api.h"
#include "../window/native_window.h"

#include <windows.h>
#include <iostream>

using namespace IxenWindowsNative;

NativeWindow* WA_CreateWindow(LPCWSTR title, int width, int height)
{
    return new NativeWindow(title, width, height);
}

void WA_DestroyWindow(NativeWindow* window)
{
    delete window;
}

LRESULT WA_ShowWindow(NativeWindow* window)
{
    if (!window)
    {
        return 1;
    }

    return window->Show();
}

LPWSTR WA_GetWindowTitle(NativeWindow* window)
{
    if (!window)
    {
        return nullptr;
    }

    return PreMarshalString(window->GetTitle());
}

void WA_SetWindowTitle(NativeWindow* window, LPCWSTR value)
{
    if (!window)
    {
        return;
    }

    window->SetTitle(value);
}

void WA_SetWindowPixelsBuffer(NativeWindow* window, void* buffer)
{
    if (!window)
    {
        return;
    }

    window->SetPixelsBuffer(buffer);
}

void WA_RegisterPaintCallBack(NativeWindow* window, void __stdcall callBack(int, int))
{
    if (!window)
    {
        return;
    }

    window->SetOnPaintCallBack(callBack);
}

void WA_RegisterPointerCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int))
{
    if (!window)
    {
        return;
    }

    window->SetOnPointerCallBack(callBack);
}

void WA_RegisterKeyCallBack(NativeWindow* window, int __stdcall callBack(int, int, int, int))
{
    if (!window)
    {
        return;
    }

    window->SetOnKeyCallBack(callBack);
}

void WA_RegisterImeCallBack(NativeWindow* window, void __stdcall callBack(int, const wchar_t*, int))
{
    if (!window)
    {
        return;
    }

    window->SetOnImeCallBack(callBack);
}

void WA_RegisterWheelCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int, int))
{
    if (!window)
    {
        return;
    }

    window->SetOnWheelCallBack(callBack);
}

void WA_WakeWindow(NativeWindow* window)
{
    if (window)
    {
        window->Wake();
    }
}

void WA_InvalidateWindow(NativeWindow* window)
{
    if (!window)
    {
        return;
    }

    window->Invalidate();
}

void WA_SetWindowCursor(NativeWindow* window, int kind)
{
    if (!window)
    {
        return;
    }

    window->SetCursorKind(kind);
}

void WA_SetWindowCursorHandle(NativeWindow* window, void* cursor)
{
    if (!window)
    {
        return;
    }

    window->SetCursorHandle(cursor);
}

unsigned int WA_GetWindowDpi(NativeWindow* window)
{
    if (!window)
    {
        return USER_DEFAULT_SCREEN_DPI;
    }

    return window->GetDpi();
}

void WA_RegisterAccessibilityCallBack(NativeWindow* window, __int64 __stdcall callBack(__int64, __int64))
{
    if (window)
    {
        window->SetOnAccessibilityCallBack(callBack);
    }
}

void WA_RegisterDropCallBack(NativeWindow* window, void __stdcall callBack(int, int, const wchar_t*))
{
    if (window)
    {
        window->SetOnDropCallBack(callBack);
    }
}

void WA_RegisterDragCallBack(NativeWindow* window, int __stdcall callBack(int, int, int, const wchar_t*))
{
    if (window)
    {
        window->SetOnDragCallBack(callBack);
    }
}

void WA_SetWindowAcceptsFiles(NativeWindow* window, int value)
{
    if (window)
    {
        window->SetAcceptsFiles(value != 0);
    }
}

void* WA_GetWindowHandle(NativeWindow* window)
{
    return window ? (void*)window->GetHandle() : nullptr;
}

void WA_RegisterSuspendCallBack(NativeWindow* window, void __stdcall callBack())
{
    if (window)
    {
        window->SetOnSuspendCallBack(callBack);
    }
}

void WA_RegisterSystemCallBack(NativeWindow* window, void __stdcall callBack(int))
{
    if (window)
    {
        window->SetOnSystemCallBack(callBack);
    }
}

void WA_RegisterHitTestCallBack(NativeWindow* window, int __stdcall callBack(int, int))
{
    if (window)
    {
        window->SetOnHitTestCallBack(callBack);
    }
}

void WA_RegisterTouchCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int))
{
    if (window)
    {
        window->SetOnTouchCallBack(callBack);
    }
}

void WA_SetWindowExtended(NativeWindow* window, int value)
{
    if (window)
    {
        window->SetExtended(value != 0);
    }
}

void WA_SetWindowStyle(NativeWindow* window, int flags)
{
    if (window)
    {
        window->SetStyle(flags);
    }
}

int WA_PickFiles(NativeWindow* window, int kind, const wchar_t* title, const wchar_t* filters,
    const wchar_t* folder, const wchar_t* name, wchar_t** result)
{
    return window ? window->PickFiles(kind, title, filters, folder, name, result) : -1;
}

void WA_RegisterThumbButtonCallBack(NativeWindow* window, void __stdcall callBack(int))
{
    if (window)
    {
        window->SetOnThumbButtonCallBack(callBack);
    }
}

int WA_SetThumbButtons(NativeWindow* window, int count, void** icons, const int* flags, const wchar_t* tips)
{
    return window ? window->SetThumbButtons(count, icons, flags, tips) : 0;
}

int WA_SetTaskbarProgress(NativeWindow* window, int state, int completed, int total)
{
    return window ? window->SetTaskbarProgress(state, completed, total) : 0;
}

void WA_RegisterTrayCallBack(NativeWindow* window, void __stdcall callBack(int, int, int))
{
    if (window)
    {
        window->SetOnTrayCallBack(callBack);
    }
}

void WA_RegisterCloseCallBack(NativeWindow* window, int __stdcall callBack())
{
    if (window)
    {
        window->SetOnCloseCallBack(callBack);
    }
}

int WA_SetTray(NativeWindow* window, int visible, void* icon, const wchar_t* tip)
{
    return window ? window->SetTray(visible, icon, tip) : 0;
}

int WA_NotifyTray(NativeWindow* window, const wchar_t* title, const wchar_t* text)
{
    return window ? window->NotifyTray(title, text) : 0;
}

int WA_GetWindowPlacement(NativeWindow* window, int* values)
{
    return window && window->GetPlacement(values) ? 1 : 0;
}

int WA_SetWindowPlacement(NativeWindow* window, int left, int top, int width, int height, int maximized)
{
    return window && window->SetPlacement(left, top, width, height, maximized != 0) ? 1 : 0;
}

int WA_CreateGlContext(NativeWindow* window)
{
    if (!window)
    {
        return 0;
    }

    return window->CreateGlContext() ? 1 : 0;
}

int WA_EnsureGlContext(NativeWindow* window)
{
    if (!window)
    {
        return 0;
    }

    return window->EnsureGlContext();
}

void WA_SwapGlBuffers(NativeWindow* window)
{
    if (window)
    {
        window->SwapGlBuffers();
    }
}
