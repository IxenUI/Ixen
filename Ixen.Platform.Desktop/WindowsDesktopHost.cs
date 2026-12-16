using Ixen.Core;
using Ixen.Platform.Windows;

namespace Ixen.Platform.Desktop
{
    internal sealed class WindowsDesktopHost : IDesktopHost
    {
        public string Backend => "Win32";

        public IImageSource CreateImageSource() => new WindowsImageSource();

        public int CreateWindow(IxenSurface surface) => IxenWindowsApplication.CreateWindow(surface);

        public int CaptureWindow(IxenSurface surface, string path, int paints)
            => IxenWindowsApplication.CaptureWindow(surface, path, paints);
    }
}
