using Ixen.Core;
using SkiaSharp;
using System;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserWindow
    {
        internal static BrowserWindow Current;

        private readonly IxenSurface _ixenSurface;
        private readonly IxenHost _host;
        private readonly BrowserScheduler _scheduler = new();
        private readonly PixelBuffer _pixelBuffer = new();

        private SKSurface _surface;
        private IntPtr _pixels;
        private int _width;
        private int _height;

        internal BrowserWindow(IxenSurface ixenSurface, Uri baseAddress)
        {
            _ixenSurface = ixenSurface;
            _ixenSurface.PreservesFrame = true;

            _host = new IxenHost(ixenSurface, BrowserInterop.RequestFrame, _scheduler, null, null,
                new BrowserImageSource(baseAddress));

            IxenSynchronizationContext.Install(ixenSurface);

            _ixenSurface.TitleChanged += OnTitleChanged;
            OnTitleChanged();
        }

        internal IxenHost Host => _host;

        private void OnTitleChanged()
        {
            if (!string.IsNullOrEmpty(_ixenSurface.Title))
            {
                BrowserInterop.SetTitle(_ixenSurface.Title);
            }
        }

        internal unsafe void Frame(double time, int width, int height, double ratio)
        {
            _scheduler.Deliver(time);

            _ixenSurface.Scale = (float)ratio;
            _pixelBuffer.EnsureAlloc(width, height);

            SKSurface surface = Surface(width, height);

            if (surface != null)
            {
                _host.Paint(surface.Canvas, width, height);

                var pixels = new Span<byte>((void*)_pixelBuffer.Ptr, _pixelBuffer.RowBytes * height);

                BrowserInterop.Present(pixels, width, height);
            }

            if (_scheduler.WantsFrames || _ixenSurface.IsDirty)
            {
                BrowserInterop.RequestFrame();
            }
        }

        private SKSurface Surface(int width, int height)
        {
            if (_surface != null && width == _width && height == _height && _pixelBuffer.Ptr == _pixels)
            {
                return _surface;
            }

            _surface?.Dispose();

            var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);

            _surface = SKSurface.Create(info, _pixelBuffer.Ptr, _pixelBuffer.RowBytes);
            _pixels = _pixelBuffer.Ptr;
            _width = width;
            _height = height;

            return _surface;
        }
    }
}
