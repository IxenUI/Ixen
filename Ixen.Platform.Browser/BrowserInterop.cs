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

        [JSImport("setTitle", MODULE)]
        internal static partial void SetTitle(string title);
    }
}
