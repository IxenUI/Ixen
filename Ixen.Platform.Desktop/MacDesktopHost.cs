using Ixen.Core;
using Ixen.Platform.Mac;

namespace Ixen.Platform.Desktop
{
    internal sealed class MacDesktopHost : IDesktopHost
    {
        public string Backend => IxenMacApplication.Backend ?? "macOS";

        public IImageSource CreateImageSource() => new MacImageSource();

        public int CreateWindow(IxenSurface surface) => IxenMacApplication.CreateWindow(surface);

        public int CaptureWindow(IxenSurface surface, string path, int paints)
            => IxenMacApplication.CaptureWindow(surface, path, paints);
    }
}
