using Ixen.Core;

namespace Ixen.Platform.Desktop
{
    internal interface IDesktopHost
    {
        string Backend { get; }

        IImageSource CreateImageSource();

        int CreateWindow(IxenSurface surface);

        int CaptureWindow(IxenSurface surface, string path, int paints);
    }
}
