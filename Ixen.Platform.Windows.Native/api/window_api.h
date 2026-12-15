#ifndef _WINDOW_API_H_
#define _WINDOW_API_H_

#include "../window/native_window.h"
#include "api_utils.h"

using namespace IxenWindowsNative;

IXEN_API_ENTRY NativeWindow* WA_CreateWindow(LPCWSTR title, int width, int height);
IXEN_API_ENTRY LRESULT WA_ShowWindow(NativeWindow* window);
IXEN_API_ENTRY void WA_DestroyWindow(NativeWindow* window);
IXEN_API_ENTRY LPWSTR WA_GetWindowTitle(NativeWindow* window);
IXEN_API_ENTRY void WA_SetWindowTitle(NativeWindow* window, LPCWSTR value);
IXEN_API_ENTRY void WA_SetWindowPixelsBuffer(NativeWindow* window, void* buffer);
IXEN_API_ENTRY void WA_RegisterPaintCallBack(NativeWindow* window, void __stdcall callBack(int, int));
IXEN_API_ENTRY void WA_RegisterPointerCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int));
IXEN_API_ENTRY void WA_RegisterKeyCallBack(NativeWindow* window, int __stdcall callBack(int, int, int, int));
IXEN_API_ENTRY void WA_RegisterImeCallBack(NativeWindow* window, void __stdcall callBack(int, const wchar_t*, int));
IXEN_API_ENTRY void WA_RegisterWheelCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int, int));
IXEN_API_ENTRY void WA_RegisterAccessibilityCallBack(NativeWindow* window, __int64 __stdcall callBack(__int64, __int64));
IXEN_API_ENTRY void WA_RegisterDropCallBack(NativeWindow* window, void __stdcall callBack(int, int, const wchar_t*));
IXEN_API_ENTRY void WA_RegisterDragCallBack(NativeWindow* window, int __stdcall callBack(int, int, int, const wchar_t*));
IXEN_API_ENTRY void WA_SetWindowAcceptsFiles(NativeWindow* window, int value);
IXEN_API_ENTRY void* WA_GetWindowHandle(NativeWindow* window);
IXEN_API_ENTRY void WA_InvalidateWindow(NativeWindow* window);
IXEN_API_ENTRY void WA_WakeWindow(NativeWindow* window);
IXEN_API_ENTRY void WA_SetWindowCursor(NativeWindow* window, int kind);
IXEN_API_ENTRY void WA_SetWindowCursorHandle(NativeWindow* window, void* cursor);
IXEN_API_ENTRY unsigned int WA_GetWindowDpi(NativeWindow* window);
IXEN_API_ENTRY void WA_RegisterSuspendCallBack(NativeWindow* window, void __stdcall callBack());
IXEN_API_ENTRY void WA_RegisterSystemCallBack(NativeWindow* window, void __stdcall callBack(int));
IXEN_API_ENTRY void WA_RegisterHitTestCallBack(NativeWindow* window, int __stdcall callBack(int, int));
IXEN_API_ENTRY void WA_RegisterTouchCallBack(NativeWindow* window, void __stdcall callBack(int, int, int, int));
IXEN_API_ENTRY void WA_SetWindowExtended(NativeWindow* window, int value);
IXEN_API_ENTRY void WA_SetWindowStyle(NativeWindow* window, int flags);
IXEN_API_ENTRY int WA_PickFiles(NativeWindow* window, int kind, const wchar_t* title, const wchar_t* filters,
    const wchar_t* folder, const wchar_t* name, wchar_t** result);
IXEN_API_ENTRY int WA_GetWindowPlacement(NativeWindow* window, int* values);
IXEN_API_ENTRY int WA_SetWindowPlacement(NativeWindow* window, int left, int top, int width, int height, int maximized);
IXEN_API_ENTRY void WA_RegisterThumbButtonCallBack(NativeWindow* window, void __stdcall callBack(int));
IXEN_API_ENTRY int WA_SetThumbButtons(NativeWindow* window, int count, void** icons, const int* flags,
    const wchar_t* tips);
IXEN_API_ENTRY int WA_SetTaskbarProgress(NativeWindow* window, int state, int completed, int total);
IXEN_API_ENTRY void WA_RegisterTrayCallBack(NativeWindow* window, void __stdcall callBack(int, int, int));
IXEN_API_ENTRY void WA_RegisterCloseCallBack(NativeWindow* window, int __stdcall callBack());
IXEN_API_ENTRY int WA_SetTray(NativeWindow* window, int visible, void* icon, const wchar_t* tip);
IXEN_API_ENTRY int WA_NotifyTray(NativeWindow* window, const wchar_t* title, const wchar_t* text);
IXEN_API_ENTRY int WA_CreateGlContext(NativeWindow* window);
IXEN_API_ENTRY int WA_EnsureGlContext(NativeWindow* window);
IXEN_API_ENTRY void WA_SwapGlBuffers(NativeWindow* window);

#endif