using System;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Linux.NativeApi
{
    internal static class LinuxApi
    {
        const string LIB_NAME = LinuxLibrary.DESKTOP;

        static LinuxApi()
        {
            LinuxLibrary.Register();
        }

        public delegate void OnPaintCallBack(int width, int height);
        public delegate void OnPointerCallBack(int kind, int x, int y, int button, int modifiers);
        public delegate void OnKeyCallBack(int kind, int keySymbol, int modifiers, int repeat);
        public delegate void OnTextCallBack([MarshalAs(UnmanagedType.LPUTF8Str)] string text);
        public delegate void OnWheelCallBack(int x, int y, int deltaX, int deltaY, int modifiers);
        public delegate void OnTimerCallBack(long id);
        public delegate void OnPreferencesCallBack();
        public delegate int OnCloseCallBack();
        public delegate void OnDropCallBack(int x, int y, [MarshalAs(UnmanagedType.LPUTF8Str)] string paths);
        public delegate int OnDragCallBack(int kind, int x, int y, [MarshalAs(UnmanagedType.LPUTF8Str)] string paths);
        public delegate int OnAccessibilityCallBack(int identifier, int action,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

        [DllImport(LIB_NAME, EntryPoint = "WA_CreateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr CreateWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string title, int width, int height);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowBackend", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr GetWindowBackend(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_ShowWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ShowWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_DestroyWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void DestroyWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowTitle", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowTitle(IntPtr windowPtr, [MarshalAs(UnmanagedType.LPUTF8Str)] string title);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowPixelsBuffer", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowPixelsBuffer(IntPtr windowPtr, IntPtr pixelsBufferPtr, int width, int height, int rowBytes);

        [DllImport(LIB_NAME, EntryPoint = "WA_InvalidateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void InvalidateWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_CloseWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void CloseWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowDpi", CallingConvention = CallingConvention.Cdecl)]
        public static extern uint GetWindowDpi(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_IsWindowPresentable", CallingConvention = CallingConvention.Cdecl)]
        public static extern int IsWindowPresentable(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursor", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursor(IntPtr windowPtr, int kind);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursorImage", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursorImage(IntPtr windowPtr, byte[] pixels, int width, int height, int hotspotX, int hotspotY);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowIcon", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowIcon(IntPtr windowPtr, int[] cardinals, int count);

        [DllImport(LIB_NAME, EntryPoint = "WA_PickFiles", CallingConvention = CallingConvention.Cdecl)]
        public static extern int PickFiles(IntPtr windowPtr, int kind, [MarshalAs(UnmanagedType.LPUTF8Str)] string title,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string filters, [MarshalAs(UnmanagedType.LPUTF8Str)] string startFolder,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string suggestedName, out IntPtr result);

        [DllImport(LIB_NAME, EntryPoint = "WA_FreePicked", CallingConvention = CallingConvention.Cdecl)]
        public static extern void FreePicked(IntPtr result);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPaintCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPaintCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPaintCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPointerCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPointerCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPointerCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterKeyCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterKeyCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnKeyCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterTextCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterTextCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnTextCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterWheelCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterWheelCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnWheelCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowAcceptsFiles", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowAcceptsFiles(IntPtr windowPtr, int accepts);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowState", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowState(IntPtr windowPtr, int command);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowState", CallingConvention = CallingConvention.Cdecl)]
        public static extern int GetWindowState(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowPlacement", CallingConvention = CallingConvention.Cdecl)]
        public static extern int SetWindowPlacement(IntPtr windowPtr, int x, int y, int width, int height, int maximized);

        [DllImport(LIB_NAME, EntryPoint = "WA_Notify", CallingConvention = CallingConvention.Cdecl)]
        public static extern int Notify([MarshalAs(UnmanagedType.LPUTF8Str)] string application,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string title, [MarshalAs(UnmanagedType.LPUTF8Str)] string message);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowPlacement", CallingConvention = CallingConvention.Cdecl)]
        public static extern int GetWindowPlacement(IntPtr windowPtr, [Out] int[] values);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDropCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDropCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDropCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDragCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDragCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDragCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPreferencesCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPreferencesCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPreferencesCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterCloseCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterCloseCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnCloseCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetClipboardText",CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr GetClipboardText(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetClipboardText", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetClipboardText(IntPtr windowPtr, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterAccessibilityCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterAccessibilityCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnAccessibilityCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityIsActive", CallingConvention = CallingConvention.Cdecl)]
        public static extern int AccessibilityIsActive(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityUpdateNode", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityUpdateNode(IntPtr windowPtr, int identifier, int parent, int role, long states, int actions, int x, int y, int width, int height, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string description, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, [MarshalAs(UnmanagedType.LPUTF8Str)] string shortcut);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityCommit", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityCommit(IntPtr windowPtr, int root, int[] order, int count);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityUpdateRange", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityUpdateRange(IntPtr windowPtr, int identifier, int hasRange, double minimum, double maximum, double value, double step);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityUpdateTable", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityUpdateTable(IntPtr windowPtr, int identifier, int rowCount, int columnCount, int rowIndex, int columnIndex);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityNotify", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityNotify(IntPtr windowPtr, int identifier, int kind, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityNotifyText", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityNotifyText(IntPtr windowPtr, int identifier, int inserted, int offset, int length, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);

        [DllImport(LIB_NAME, EntryPoint = "WA_Schedule", CallingConvention = CallingConvention.Cdecl)]
        public static extern long Schedule(int delayMilliseconds, int repeat, [MarshalAs(UnmanagedType.FunctionPtr)] OnTimerCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_Cancel", CallingConvention = CallingConvention.Cdecl)]
        public static extern void Cancel(long identifier);

        [DllImport(LIB_NAME, EntryPoint = "WA_PrefersReducedMotion", CallingConvention = CallingConvention.Cdecl)]
        public static extern int PrefersReducedMotion();

        [DllImport(LIB_NAME, EntryPoint = "WA_PrefersHighContrast", CallingConvention = CallingConvention.Cdecl)]
        public static extern int PrefersHighContrast();

        [DllImport(LIB_NAME, EntryPoint = "WA_TextScale", CallingConvention = CallingConvention.Cdecl)]
        public static extern int TextScale();
    }
}
