using System.Runtime.InteropServices.JavaScript;

namespace Ixen.Platform.Browser
{
    internal static partial class BrowserExports
    {
        [JSExport]
        internal static void OnFrame(double time, int width, int height, double ratio)
            => BrowserWindow.Current?.Frame(time, width, height, ratio);
    }
}
