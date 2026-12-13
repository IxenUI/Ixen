using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace Ixen.Platform.Browser
{
    internal static partial class BrowserInterop
    {
        internal const string MODULE = "ixen";

        [JSImport("attach", MODULE)]
        internal static partial Task Attach(string canvasId);

        [JSImport("requestFrame", MODULE)]
        internal static partial void RequestFrame();

        [JSImport("present", MODULE)]
        internal static partial void Present([JSMarshalAs<JSType.MemoryView>] Span<byte> pixels, int width, int height);

        [JSImport("setTitle", MODULE)]
        internal static partial void SetTitle(string title);
    }
}
