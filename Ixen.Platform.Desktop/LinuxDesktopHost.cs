using Ixen.Core;
using Ixen.Platform.Linux;

namespace Ixen.Platform.Desktop
{
    internal sealed class LinuxDesktopHost : IDesktopHost
    {
        public string Backend => IxenLinuxApplication.Backend;

        public IImageSource CreateImageSource() => new LinuxImageSource();

        public int CreateWindow(IxenSurface surface) => IxenLinuxApplication.CreateWindow(surface);

        public int CaptureWindow(IxenSurface surface, string path, int paints)
            => IxenLinuxApplication.CaptureWindow(surface, path, paints);
    }
}
