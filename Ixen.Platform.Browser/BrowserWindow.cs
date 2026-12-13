using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual.Styles.Descriptors;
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

            _host = new IxenHost(ixenSurface, BrowserInterop.RequestFrame, _scheduler, null, SetCursor,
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

        private const int POINTER_MOVE = 0;
        private const int POINTER_DOWN = 1;
        private const int POINTER_UP = 2;
        private const int POINTER_LEAVE = 3;
        private const int POINTER_CANCEL = 4;
        private const int KIND_TOUCH = 1;

        private string _cursor;

        private void SetCursor(CursorKind kind, CursorImage image)
        {
            string css = BrowserCursors.Css(kind, image);

            if (css != _cursor)
            {
                _cursor = css;
                BrowserInterop.SetCursor(css);
            }
        }

        private static PointerButton ButtonOf(int button)
        {
            switch (button)
            {
                case 0:
                    return PointerButton.Left;
                case 1:
                    return PointerButton.Middle;
                case 2:
                    return PointerButton.Right;
                default:
                    return PointerButton.None;
            }
        }

        internal void Pointer(int action, float x, float y, int button, int kind, int pointerId, int modifiers)
        {
            PointerKind pointerKind = kind == KIND_TOUCH ? PointerKind.Touch : PointerKind.Mouse;
            KeyModifiers keys = BrowserKeys.Modifiers(modifiers);

            switch (action)
            {
                case POINTER_MOVE:
                    _host.PointerMove(x, y, pointerKind, pointerId);
                    break;
                case POINTER_DOWN:
                    _host.PointerDown(x, y, ButtonOf(button), pointerKind, pointerId, keys);
                    break;
                case POINTER_UP:
                    _host.PointerUp(x, y, ButtonOf(button), pointerKind, pointerId, keys);
                    break;
                case POINTER_LEAVE:
                    _host.PointerLeave();
                    break;
                case POINTER_CANCEL:
                    _host.PointerCaptureLost();
                    break;
            }
        }

        internal void Wheel(float x, float y, float deltaX, float deltaY, int modifiers)
            => _host.PointerWheel(x, y, deltaX, deltaY, BrowserKeys.Modifiers(modifiers));

        internal bool KeyDown(string code, string key, int modifiers, bool repeat)
        {
            Key mapped = BrowserKeys.Map(code, key);

            return mapped != Key.None && _host.KeyDown(mapped, BrowserKeys.Modifiers(modifiers), repeat);
        }

        internal bool KeyUp(string code, string key, int modifiers)
        {
            Key mapped = BrowserKeys.Map(code, key);

            if (mapped != Key.None)
            {
                _host.KeyUp(mapped, BrowserKeys.Modifiers(modifiers));
            }

            return false;
        }

        internal void Text(string text) => _host.TextInput(text);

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
