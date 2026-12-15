using System.Runtime.InteropServices.JavaScript;

namespace Ixen.Platform.Browser
{
    internal static partial class BrowserExports
    {
        [JSExport]
        internal static void OnFrame(double time, int width, int height, double ratio)
            => BrowserWindow.Current?.Frame(time, width, height, ratio);

        [JSExport]
        internal static void OnPointer(int action, double x, double y, int button, int kind, int pointerId, int modifiers)
            => BrowserWindow.Current?.Pointer(action, (float)x, (float)y, button, kind, pointerId, modifiers);

        [JSExport]
        internal static void OnWheel(double x, double y, double deltaX, double deltaY, int modifiers)
            => BrowserWindow.Current?.Wheel((float)x, (float)y, (float)deltaX, (float)deltaY, modifiers);

        [JSExport]
        internal static bool OnKeyDown(string code, string key, int modifiers, bool repeat)
            => BrowserWindow.Current != null && BrowserWindow.Current.KeyDown(code, key, modifiers, repeat);

        [JSExport]
        internal static void OnKeyUp(string code, string key, int modifiers)
            => BrowserWindow.Current?.KeyUp(code, key, modifiers);

        [JSExport]
        internal static void OnText(string text) => BrowserWindow.Current?.Text(text);

        [JSExport]
        internal static void OnComposition(string text, int caret) => BrowserWindow.Current?.Composition(text, caret);

        [JSExport]
        internal static void OnCommit(string text) => BrowserWindow.Current?.Commit(text);

        [JSExport]
        internal static void OnPaste(string text, string code, string key, int modifiers)
            => BrowserWindow.Current?.Paste(text, code, key, modifiers);

        [JSExport]
        internal static void OnAccessibleAction(int id, int kind) => BrowserWindow.Current?.Accessible(id, kind);

        [JSExport]
        internal static void OnPreferences() => BrowserWindow.Current?.PreferencesChanged();

        [JSExport]
        internal static void OnNetwork() => BrowserWindow.Current?.NetworkChanged();

        [JSExport]
        internal static void OnHistory(int position, string location) => BrowserWindow.Current?.HistoryPopped(position, location);

        [JSExport]
        internal static string Describe() => BrowserWindow.Current?.Describe();

        [JSExport]
        internal static void RepaintWhole() => BrowserWindow.Current?.RepaintWhole();

        [JSExport]
        internal static bool AcceptsFiles() => BrowserWindow.Current != null && BrowserWindow.Current.AcceptsFiles;

        [JSExport]
        internal static void OnDropFiles(double x, double y, string files)
            => BrowserWindow.Current?.DropFiles((float)x, (float)y, files);

        [JSExport]
        internal static bool IsTextActive() => BrowserWindow.Current != null && BrowserWindow.Current.IsTextActive;
    }
}
