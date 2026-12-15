using System.Runtime.InteropServices.JavaScript;

namespace Ixen.Platform.Browser
{
    internal static partial class BrowserExports
    {
        private static BrowserWindow Window
        {
            get
            {
                BrowserWindow window = BrowserWindow.Current;
                window?.Enter();
                return window;
            }
        }

        [JSExport]
        internal static void OnFrame(double time, int width, int height, double ratio)
            => Window?.Frame(time, width, height, ratio);

        [JSExport]
        internal static void OnPointer(int action, double x, double y, int button, int kind, int pointerId, int modifiers)
            => Window?.Pointer(action, (float)x, (float)y, button, kind, pointerId, modifiers);

        [JSExport]
        internal static void OnWheel(double x, double y, double deltaX, double deltaY, int modifiers)
            => Window?.Wheel((float)x, (float)y, (float)deltaX, (float)deltaY, modifiers);

        [JSExport]
        internal static bool OnKeyDown(string code, string key, int modifiers, bool repeat)
        {
            BrowserWindow window = Window;
            return window != null && window.KeyDown(code, key, modifiers, repeat);
        }

        [JSExport]
        internal static void OnKeyUp(string code, string key, int modifiers)
            => Window?.KeyUp(code, key, modifiers);

        [JSExport]
        internal static void OnText(string text) => Window?.Text(text);

        [JSExport]
        internal static void OnComposition(string text, int caret) => Window?.Composition(text, caret);

        [JSExport]
        internal static void OnCommit(string text) => Window?.Commit(text);

        [JSExport]
        internal static void OnPaste(string text, string code, string key, int modifiers)
            => Window?.Paste(text, code, key, modifiers);

        [JSExport]
        internal static void OnAccessibleAction(int id, int kind) => Window?.Accessible(id, kind);

        [JSExport]
        internal static void OnPreferences() => Window?.PreferencesChanged();

        [JSExport]
        internal static void OnNetwork() => Window?.NetworkChanged();

        [JSExport]
        internal static void OnHistory(int position, string location) => Window?.HistoryPopped(position, location);

        [JSExport]
        internal static string Describe() => BrowserWindow.Current?.Describe();

        [JSExport]
        internal static void RepaintWhole() => Window?.RepaintWhole();

        [JSExport]
        internal static bool AcceptsFiles() => BrowserWindow.Current != null && BrowserWindow.Current.AcceptsFiles;

        [JSExport]
        internal static void OnDropFiles(double x, double y, string files)
            => Window?.DropFiles((float)x, (float)y, files);

        [JSExport]
        internal static bool IsTextActive() => BrowserWindow.Current != null && BrowserWindow.Current.IsTextActive;
    }
}
