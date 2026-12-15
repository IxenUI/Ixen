#ifndef _NATIVE_WINDOW_H_
#define _NATIVE_WINDOW_H_

#include <windows.h>
#include <shobjidl.h>
#include <shellapi.h>
#include <map>
#include <string>

using namespace std;

namespace IxenWindowsNative
{
    class FileDropTarget;

    class NativeWindow
    {
    private:
        static int _windowNum;
        static bool _dpiAwarenessSet;
        static map<HWND, NativeWindow*> _windowsByHandle;
        static LRESULT CALLBACK WindowProc(HWND handle, UINT msg, WPARAM wParam, LPARAM lParam);
        static void EnsureDpiAwareness();
        void ApplyCursor(HCURSOR cursor);

        HWND _handle = nullptr;
        void (*_paintCallBack)(int, int) = nullptr;
        void (*_pointerCallBack)(int, int, int, int) = nullptr;
        int (*_keyCallBack)(int, int, int, int) = nullptr;
        void (*_imeCallBack)(int, const wchar_t*, int) = nullptr;
        void (*_wheelCallBack)(int, int, int, int, int) = nullptr;
        __int64 (*_accessibilityCallBack)(__int64, __int64) = nullptr;
        void (*_dropCallBack)(int, int, const wchar_t*) = nullptr;
        int (*_dragCallBack)(int, int, int, const wchar_t*) = nullptr;
        void (*_suspendCallBack)() = nullptr;
        void (*_systemCallBack)(int) = nullptr;
        int (*_hitTestCallBack)(int, int) = nullptr;
        void (*_touchCallBack)(int, int, int, int) = nullptr;
        void (*_thumbButtonCallBack)(int) = nullptr;
        void (*_trayCallBack)(int, int, int) = nullptr;
        int (*_closeCallBack)() = nullptr;
        void* _pixelsBuffer = nullptr;
        bool _extended = false;
        int _logicalWidth = 0;
        int _logicalHeight = 0;
        HCURSOR _cursor = nullptr;
        HDC _deviceContext = nullptr;
        HGLRC _glContext = nullptr;

        bool _trackingMouse = false;
        bool _trackingNonClient = false;

        WINDOWPLACEMENT _placement = {};
        bool _placed = false;
        bool _startMaximized = false;
        bool _positioned = false;
        bool _centered = false;
        void Center();
        bool PlacementOf(WINDOWPLACEMENT* placement);

        FileDropTarget* _fileDropTarget = nullptr;
        bool _acceptsFiles = false;
        bool _oleDrop = false;

        static const int THUMB_BUTTON_COUNT = 7;
        ITaskbarList3* _taskbar = nullptr;
        bool _taskbarReady = false;
        bool _thumbsAdded = false;
        bool _comInitialized = false;
        static UINT TaskbarCreatedMessage();
        LRESULT HandleTaskbarCreated();
        void ReleaseTaskbar();
        ITaskbarList3* Taskbar();

        bool _trayShown = false;
        HICON _trayIcon = nullptr;
        wstring _trayTip;
        static UINT ShellCreatedMessage();
        void FillTray(NOTIFYICONDATAW& data);
        bool AddTray();
        LRESULT HandleTray(WPARAM wParam, LPARAM lParam);

        RECT _clientRect = {};
        BITMAPINFOHEADER _bitmapInfoHeader = {};

        LRESULT StartEventLoop();
        LRESULT CALLBACK Proc(UINT msg, WPARAM wParam, LPARAM lParam);
        LRESULT HandleDestroy();
        LRESULT HandlePaint();
        LRESULT HandlePointer(int kind, int button, LPARAM lParam);
        LRESULT HandleMouseLeave();
        bool HandleTouch(UINT msg, WPARAM wParam, LPARAM lParam);
        LRESULT HandleCaptureLost();
        LRESULT HandleDpiChanged(LPARAM lParam);
        LRESULT HandleDisplayChange();
        LRESULT HandlePower(WPARAM wParam);
        void NotifySystemChange(int kind);
        void ClampToWorkArea();
        bool HandleKey(int kind, WPARAM wParam, LPARAM lParam);
        bool HandleAppCommand(LPARAM lParam);
        LRESULT HandleComposition(LPARAM lParam);
        LRESULT HandleEndComposition();
        LRESULT HandleWheel(WPARAM wParam, LPARAM lParam, bool horizontal);
        LRESULT HandleSetCursor(LPARAM lParam);
        LRESULT HandleDropFiles(WPARAM wParam);
        LRESULT HandleGetObject(WPARAM wParam, LPARAM lParam);
        void DestroyGlContext();
        static int GetModifiers();
        void ApplyLogicalSize(int logicalWidth, int logicalHeight);
        int FrameThickness();
        LRESULT HandleNcCalcSize(WPARAM wParam, LPARAM lParam);
        LRESULT HandleNcHitTest(LPARAM lParam);
        bool HandleNcPointer(int kind, WPARAM wParam, LPARAM lParam);
        LRESULT HandleNcMouseLeave();

    public:
        NativeWindow(LPCWSTR title, int width, int height);

        static NativeWindow* GetFromHandle(HWND handle);

        LRESULT Show();
        LPWSTR GetTitle();
        void SetTitle(LPCWSTR value);
        void Invalidate();
        void Wake();
        void SetCursorKind(int kind);
        static HCURSOR DragCursor(int resource, LPCWSTR fallback);
        void SetCursorHandle(void* cursor);
        UINT GetDpi();
        bool CreateGlContext();
        int EnsureGlContext();
        void SwapGlBuffers();
        bool HasGlContext() { return _glContext != nullptr; }

        HWND GetHandle() { return _handle; }
        void SetPixelsBuffer(void* buffer) { _pixelsBuffer = buffer; }
        void SetOnPaintCallBack(void __stdcall callback(int, int)) { _paintCallBack = callback; }
        void SetOnPointerCallBack(void __stdcall callback(int, int, int, int)) { _pointerCallBack = callback; }
        void SetOnKeyCallBack(int __stdcall callback(int, int, int, int)) { _keyCallBack = callback; }
        void SetOnImeCallBack(void __stdcall callback(int, const wchar_t*, int)) { _imeCallBack = callback; }
        void SetOnWheelCallBack(void __stdcall callback(int, int, int, int, int)) { _wheelCallBack = callback; }
        void SetOnAccessibilityCallBack(__int64 __stdcall callback(__int64, __int64)) { _accessibilityCallBack = callback; }
        void SetOnDropCallBack(void __stdcall callback(int, int, const wchar_t*)) { _dropCallBack = callback; }
        void SetOnDragCallBack(int __stdcall callback(int, int, int, const wchar_t*)) { _dragCallBack = callback; }
        bool DragFilesAt(POINTL screen, const wchar_t* paths);
        void LeaveFiles();
        void DropFilesAt(POINTL screen, const wchar_t* paths);
        void SetOnSuspendCallBack(void __stdcall callback()) { _suspendCallBack = callback; }
        void SetOnSystemCallBack(void __stdcall callback(int)) { _systemCallBack = callback; }
        void SetAcceptsFiles(bool value);
        void SetOnHitTestCallBack(int __stdcall callback(int, int)) { _hitTestCallBack = callback; }
        void SetOnTouchCallBack(void __stdcall callback(int, int, int, int)) { _touchCallBack = callback; }
        void SetExtended(bool value);
        void SetStyle(int flags);
        bool GetPlacement(int* values);
        int PickFiles(int kind, const wchar_t* title, const wchar_t* filters, const wchar_t* folder,
            const wchar_t* name, wchar_t** result);
        bool SetPlacement(int left, int top, int width, int height, bool maximized);
        void SetOnThumbButtonCallBack(void __stdcall callback(int)) { _thumbButtonCallBack = callback; }
        int SetThumbButtons(int count, void** icons, const int* flags, const wchar_t* tips);
        int SetTaskbarProgress(int state, int completed, int total);
        void SetOnTrayCallBack(void __stdcall callback(int, int, int)) { _trayCallBack = callback; }
        void SetOnCloseCallBack(int __stdcall callback()) { _closeCallBack = callback; }
        int SetTray(int visible, void* icon, const wchar_t* tip);
        int NotifyTray(const wchar_t* title, const wchar_t* text);
    };
}

#endif