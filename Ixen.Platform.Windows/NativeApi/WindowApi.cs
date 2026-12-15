using System;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Windows.NativeApi
{
    internal static class WindowApi
    {
        const string LIB_NAME = "Ixen.Platform.Windows.Native.dll";

        public delegate void OnPaintCallBack(int width, int height);
        public delegate void OnPointerCallBack(int kind, int x, int y, int button);
        public delegate int OnKeyCallBack(int kind, int keyCode, int modifiers, int repeat);
        public delegate void OnImeCallBack(int kind,
            [MarshalAs(UnmanagedType.LPWStr)] string text, int caret);
        public delegate void OnWheelCallBack(int x, int y, int deltaX, int deltaY, int modifiers);
        public delegate IntPtr OnAccessibilityCallBack(IntPtr wParam, IntPtr lParam);
        public delegate void OnDropCallBack(int x, int y,
            [MarshalAs(UnmanagedType.LPWStr)] string paths);
        public delegate int OnDragCallBack(int kind, int x, int y,
            [MarshalAs(UnmanagedType.LPWStr)] string paths);
        public delegate void OnSuspendCallBack();
        public delegate void OnSystemCallBack(int kind);
        public delegate int OnHitTestCallBack(int x, int y);
        public delegate void OnTouchCallBack(int kind, int x, int y, int id);
        public delegate void OnThumbButtonCallBack(int id);
        public delegate void OnTrayCallBack(int kind, int x, int y);
        public delegate int OnCloseCallBack();

        [DllImport(LIB_NAME, EntryPoint = "WA_CreateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr CreateWindow([MarshalAs(UnmanagedType.LPWStr)] string title, int width, int height);

        [DllImport(LIB_NAME, EntryPoint = "WA_ShowWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ShowWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_DestroyWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void DestroyWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowTitle", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.LPWStr)]
        public static extern string GetWindowTitle(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowTitle", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern void SetWindowTitle(IntPtr windowPtr, [MarshalAs(UnmanagedType.LPWStr)] string title);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowPixelsBuffer", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern void SetWindowPixelsBuffer(IntPtr windowPtr, IntPtr pixelsBufferPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPaintCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPaintCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPaintCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPointerCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPointerCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPointerCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterImeCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterImeCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnImeCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterKeyCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterKeyCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnKeyCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterWheelCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterWheelCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnWheelCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_InvalidateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void InvalidateWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_WakeWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void WakeWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursor", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursor(IntPtr windowPtr, int kind);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursorHandle", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursorHandle(IntPtr windowPtr, IntPtr cursor);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterAccessibilityCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterAccessibilityCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnAccessibilityCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDropCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDropCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDropCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_PickFiles", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int PickFiles(IntPtr windowPtr, int kind,
            [MarshalAs(UnmanagedType.LPWStr)] string title, [MarshalAs(UnmanagedType.LPWStr)] string filters,
            [MarshalAs(UnmanagedType.LPWStr)] string folder, [MarshalAs(UnmanagedType.LPWStr)] string name,
            out IntPtr result);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowPlacement",CallingConvention = CallingConvention.Cdecl)]
        public static extern int GetWindowPlacement(IntPtr windowPtr, [Out] int[] values);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowPlacement", CallingConvention = CallingConvention.Cdecl)]
        public static extern int SetWindowPlacement(IntPtr windowPtr, int left, int top, int width, int height, int maximized);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDragCallBack",CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDragCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDragCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowAcceptsFiles",CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowAcceptsFiles(IntPtr windowPtr, int value);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowHandle", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr GetWindowHandle(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowDpi", CallingConvention = CallingConvention.Cdecl)]
        public static extern uint GetWindowDpi(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterSuspendCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterSuspendCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnSuspendCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterSystemCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterSystemCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnSystemCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterHitTestCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterHitTestCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnHitTestCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterTouchCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterTouchCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnTouchCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowExtended", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowExtended(IntPtr windowPtr, int value);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowStyle", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowStyle(IntPtr windowPtr, int flags);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterThumbButtonCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterThumbButtonCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnThumbButtonCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetThumbButtons", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int SetThumbButtons(IntPtr windowPtr, int count, IntPtr[] icons, int[] flags,
            [MarshalAs(UnmanagedType.LPWStr)] string tips);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetTaskbarProgress", CallingConvention = CallingConvention.Cdecl)]
        public static extern int SetTaskbarProgress(IntPtr windowPtr, int state, int completed, int total);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterTrayCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterTrayCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnTrayCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterCloseCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterCloseCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnCloseCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetTray",CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int SetTray(IntPtr windowPtr, int visible, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string tip);

        [DllImport(LIB_NAME, EntryPoint = "WA_NotifyTray", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int NotifyTray(IntPtr windowPtr, [MarshalAs(UnmanagedType.LPWStr)] string title,
            [MarshalAs(UnmanagedType.LPWStr)] string text);

        [DllImport(LIB_NAME, EntryPoint = "WA_CreateGlContext", CallingConvention = CallingConvention.Cdecl)]
        public static extern int CreateGlContext(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_EnsureGlContext", CallingConvention = CallingConvention.Cdecl)]
        public static extern int EnsureGlContext(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SwapGlBuffers", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SwapGlBuffers(IntPtr windowPtr);
    }
}
