using System;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Mac.NativeApi
{
    internal static class MacApi
    {
        const string LIB_NAME = "libixen";

        public delegate void OnPaintCallBack(int width, int height);
        public delegate void OnPointerCallBack(int kind, int x, int y, int button);
        public delegate void OnKeyCallBack(int kind, int keyCode, int modifiers, int repeat);
        public delegate void OnImeCallBack(int kind, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, int caret);
        public delegate void OnWheelCallBack(int x, int y, int deltaX, int deltaY, int modifiers);
        public delegate void OnDropCallBack(int x, int y, [MarshalAs(UnmanagedType.LPUTF8Str)] string paths);
        public delegate void OnSuspendCallBack();
        public delegate void OnPreferencesCallBack();
        public delegate int OnCloseCallBack();
        public delegate int OnDragCallBack(int kind, int x, int y, [MarshalAs(UnmanagedType.LPUTF8Str)] string paths);
        public delegate void OnTimerCallBack(long id);
        public delegate int OnAccessibilityCallBack(int identifier, int action, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

        [DllImport(LIB_NAME, EntryPoint = "WA_CreateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr CreateWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string title, int width, int height);

        [DllImport(LIB_NAME, EntryPoint = "WA_ShowWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ShowWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_DestroyWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void DestroyWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_CloseWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void CloseWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetApplicationIcon", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetApplicationIcon(byte[] bytes, int length);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowTitle", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowTitle(IntPtr windowPtr, [MarshalAs(UnmanagedType.LPUTF8Str)] string title);

        [DllImport(LIB_NAME, EntryPoint = "WA_IsWindowFullScreen", CallingConvention = CallingConvention.Cdecl)]
        public static extern int IsWindowFullScreen(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowFullScreen", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowFullScreen(IntPtr windowPtr, int fullScreen);

        [DllImport(LIB_NAME, EntryPoint = "WA_CreateMetal", CallingConvention = CallingConvention.Cdecl)]
        public static extern int CreateMetal(IntPtr windowPtr, out IntPtr device, out IntPtr queue);

        [DllImport(LIB_NAME, EntryPoint = "WA_NextDrawable", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr NextDrawable(IntPtr windowPtr, int width, int height);

        [DllImport(LIB_NAME, EntryPoint = "WA_PresentDrawable", CallingConvention = CallingConvention.Cdecl)]
        public static extern void PresentDrawable(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowFrame", CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr GetWindowFrame(IntPtr windowPtr, out int rowBytes);

        [DllImport(LIB_NAME, EntryPoint = "WA_InvalidateWindow", CallingConvention = CallingConvention.Cdecl)]
        public static extern void InvalidateWindow(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetWindowDpi", CallingConvention = CallingConvention.Cdecl)]
        public static extern uint GetWindowDpi(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_IsWindowPresentable", CallingConvention = CallingConvention.Cdecl)]
        public static extern int IsWindowPresentable(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursor", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursor(IntPtr windowPtr, int kind);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowCursorImage", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowCursorImage(IntPtr windowPtr, byte[] bytes, int length, int hotspotX, int hotspotY);

        [DllImport(LIB_NAME, EntryPoint = "WA_SetWindowAcceptsFiles", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetWindowAcceptsFiles(IntPtr windowPtr, int accepts);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPaintCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPaintCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPaintCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPointerCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPointerCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPointerCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterKeyCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterKeyCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnKeyCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterImeCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterImeCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnImeCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterWheelCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterWheelCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnWheelCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDropCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDropCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDropCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterSuspendCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterSuspendCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnSuspendCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterDragCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterDragCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnDragCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterPreferencesCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterPreferencesCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnPreferencesCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterCloseCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterCloseCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnCloseCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetClipboardText",CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr GetClipboardText();

        [DllImport(LIB_NAME, EntryPoint = "WA_SetClipboardText", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetClipboardText([MarshalAs(UnmanagedType.LPUTF8Str)] string text);

        [DllImport(LIB_NAME, EntryPoint = "WA_Schedule", CallingConvention = CallingConvention.Cdecl)]
        public static extern long Schedule(int delayMilliseconds, int repeat, [MarshalAs(UnmanagedType.FunctionPtr)] OnTimerCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_Cancel", CallingConvention = CallingConvention.Cdecl)]
        public static extern void Cancel(long id);

        [DllImport(LIB_NAME, EntryPoint = "WA_PrefersReducedMotion", CallingConvention = CallingConvention.Cdecl)]
        public static extern int PrefersReducedMotion();

        [DllImport(LIB_NAME, EntryPoint = "WA_PrefersHighContrast", CallingConvention = CallingConvention.Cdecl)]
        public static extern int PrefersHighContrast();

        [DllImport(LIB_NAME, EntryPoint = "WA_SetTextInputRect", CallingConvention = CallingConvention.Cdecl)]
        public static extern void SetTextInputRect(IntPtr windowPtr, int has, float x, float y, float width, float height);

        [DllImport(LIB_NAME, EntryPoint = "WA_GetSystemColors", CallingConvention = CallingConvention.Cdecl)]
        public static extern void GetSystemColors([Out] int[] colors, int count);

        [DllImport(LIB_NAME, EntryPoint = "WA_RegisterAccessibilityCallBack", CallingConvention = CallingConvention.Cdecl)]
        public static extern void RegisterAccessibilityCallBack(IntPtr windowPtr, [MarshalAs(UnmanagedType.FunctionPtr)] OnAccessibilityCallBack callback);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityIsActive", CallingConvention = CallingConvention.Cdecl)]
        public static extern int AccessibilityIsActive(IntPtr windowPtr);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityUpdateNode", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityUpdateNode(IntPtr windowPtr, int identifier, int parent, [MarshalAs(UnmanagedType.LPUTF8Str)] string role, int states, int actions, int toggle, int x, int y, int width, int height, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, [MarshalAs(UnmanagedType.LPUTF8Str)] string help);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityCommit", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityCommit(IntPtr windowPtr, int root, int[] order, int count);

        [DllImport(LIB_NAME, EntryPoint = "WA_AccessibilityNotify", CallingConvention = CallingConvention.Cdecl)]
        public static extern void AccessibilityNotify(IntPtr windowPtr, int identifier, int kind, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
    }
}
