using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace Ixen.Platform.Browser
{
    internal static partial class BrowserInterop
    {
        internal const string MODULE = "ixen";

        [JSImport("attach", MODULE)]
        internal static partial Task<bool> Attach(string canvasId);

        [JSImport("writeClipboard", MODULE)]
        internal static partial void WriteClipboard(string text);

        [JSImport("setTextInput", MODULE)]
        internal static partial void SetTextInput(bool active, double x, double y, double height, bool masked, bool multiline,
            string label, string text, int selectionStart, int selectionEnd, bool backward);

        [JSImport("syncAccessibility", MODULE)]
        internal static partial void SyncAccessibility(string updates, string removed, string order, int root, int focused);

        [JSImport("setCursor", MODULE)]
        internal static partial void SetCursor(string css);

        [JSImport("requestFrame", MODULE)]
        internal static partial void RequestFrame();

        [JSImport("present", MODULE)]
        internal static partial void Present([JSMarshalAs<JSType.MemoryView>] Span<byte> pixels, int width, int height);

        [JSImport("presentRows", MODULE)]
        internal static partial bool PresentRows([JSMarshalAs<JSType.MemoryView>] Span<byte> rows, int width, int height,
            int left, int top, int right, int bottom);

        [JSImport("setTitle", MODULE)]
        internal static partial void SetTitle(string title);

        [JSImport("preferences", MODULE)]
        internal static partial string Preferences();

        [JSImport("isOnline", MODULE)]
        internal static partial bool IsOnline();

        [JSImport("watchNetwork", MODULE)]
        internal static partial void WatchNetwork();

        [JSImport("historyWrite", MODULE)]
        internal static partial void HistoryWrite(string url, int position, bool push);

        [JSImport("historyGo", MODULE)]
        internal static partial void HistoryGo(int delta);

        [JSImport("historyStart", MODULE)]
        internal static partial string HistoryStart();

        [JSImport("pickFiles", MODULE)]
        internal static partial Task<string> PickFiles(string accept, bool multiple);

        [JSImport("pickSave", MODULE)]
        internal static partial Task<string> PickSave(string name, string accept);

        [JSImport("fileSize", MODULE)]
        internal static partial int FileSize(int id);

        [JSImport("fileRead", MODULE)]
        internal static partial void FileRead(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> target);

        [JSImport("fileWrite", MODULE)]
        internal static partial void FileWrite(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> bytes);
    }
}
