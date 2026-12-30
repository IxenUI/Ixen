using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Platform.Linux.Accessibility;
using Ixen.Platform.Linux.NativeApi;
using SkiaSharp;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Linux
{
    internal class LinuxWindow : IDisposable
    {
        private const float DEFAULT_DPI = 96f;
        private const float WHEEL_DELTA = 120f;
        private const float PERCENT = 100f;

        private IntPtr _windowPtr;

        private readonly PixelBuffer _pixelBuffer = new PixelBuffer();
        private SKSurface _surface;
        private IntPtr _pixels;
        private int _width;
        private int _height;

        private readonly LinuxCursorImages _cursorImages = new();
        private readonly LinuxApi.OnPaintCallBack _onPaint;
        private readonly LinuxApi.OnPointerCallBack _onPointer;
        private readonly LinuxApi.OnKeyCallBack _onKey;
        private readonly LinuxApi.OnTextCallBack _onText;
        private readonly LinuxApi.OnWheelCallBack _onWheel;
        private readonly LinuxApi.OnPreferencesCallBack _onPreferences;
        private readonly LinuxApi.OnDropCallBack _onDrop;
        private readonly LinuxApi.OnDragCallBack _onDrag;
        private readonly LinuxApi.OnCloseCallBack _onClose;
        private static readonly char[] _dropSeparator = { '\n' };
        private bool _acceptsFiles;
        private LinuxWindowControl _control;

        private readonly IxenSurface _ixenSurface;
        private readonly IxenHost _host;
        private readonly LinuxAccessibility _accessibility;

        public LinuxWindow(IxenSurface ixenSurface)
        {
            LinuxLibrary.Register();
            _ixenSurface = ixenSurface;
            ReadPreferences();
            _ixenSurface.PreservesFrame = true;

            _host = new IxenHost(ixenSurface, RequestRepaint, new LinuxScheduler(),
                new LinuxClipboard(() => _windowPtr), SetCursor, new LinuxImageSource(), null,
                CanPresent);

            IxenSynchronizationContext.Install(ixenSurface);

            _accessibility = new LinuxAccessibility(ixenSurface, () => _windowPtr);

            _onPaint = OnPaint;
            _onPointer = OnPointer;
            _onKey = OnKey;
            _onText = OnText;
            _onWheel = OnWheel;
            _onPreferences = OnPreferences;
            _onDrop = OnDrop;
            _onDrag = OnDrag;
            _onClose = OnClose;

            _windowPtr = LinuxApi.CreateWindow(_ixenSurface.Title ?? string.Empty,
                _ixenSurface.InitOptions.Width, _ixenSurface.InitOptions.Height);

            if (_windowPtr == IntPtr.Zero)
            {
                throw new Exception("Could not initialize the Linux window");
            }

            _ixenSurface.TitleChanged += OnTitleChanged;
            _control = new LinuxWindowControl(() => _windowPtr, ReadPlacement, () => _ixenSurface.Post(CloseNow), Notify);
            _ixenSurface.Window = _control;

            ApplyPlacement(_ixenSurface.InitOptions);

            if (_ixenSurface.Files == null)
            {
                _ixenSurface.Files = new LinuxFilePicker(() => _windowPtr);
            }

            Backend = Marshal.PtrToStringUTF8(LinuxApi.GetWindowBackend(_windowPtr));

            SetIcon(_ixenSurface.InitOptions.Icon);
        }

        private void SetIcon(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            using (Stream stream = new LinuxImageSource().Open(name))
            {
                if (stream == null)
                {
                    return;
                }

                using (SKBitmap bitmap = SKBitmap.Decode(stream))
                {
                    int[] cardinals = LinuxIcon.Cardinals(bitmap);

                    if (cardinals != null)
                    {
                        LinuxApi.SetWindowIcon(_windowPtr, cardinals, cardinals.Length);
                    }
                }
            }
        }

        public string Backend { get; }

        private int OnClose() => _host.AllowsClose(_control.AllowsClose) ? 1 : 0;

        public int Show()
        {
            LinuxApi.RegisterPaintCallBack(_windowPtr, _onPaint);
            LinuxApi.RegisterPointerCallBack(_windowPtr, _onPointer);
            LinuxApi.RegisterKeyCallBack(_windowPtr, _onKey);
            LinuxApi.RegisterTextCallBack(_windowPtr, _onText);
            LinuxApi.RegisterWheelCallBack(_windowPtr, _onWheel);
            LinuxApi.RegisterPreferencesCallBack(_windowPtr, _onPreferences);
            LinuxApi.RegisterDropCallBack(_windowPtr, _onDrop);
            LinuxApi.RegisterDragCallBack(_windowPtr, _onDrag);
            LinuxApi.RegisterCloseCallBack(_windowPtr, _onClose);

            _accessibility.Register();

            _ixenSurface.Post(ApplyStartState);

            return LinuxApi.ShowWindow(_windowPtr);
        }

        private void OnPaint(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            _ixenSurface.Presentable = CanPresent();
            _ixenSurface.Scale = LinuxApi.GetWindowDpi(_windowPtr) / DEFAULT_DPI;

            _pixelBuffer.EnsureAlloc(width, height);

            SKSurface surface = Surface(width, height);

            if (surface == null)
            {
                return;
            }

            _host.Paint(surface.Canvas, width, height);

            LinuxApi.SetWindowPixelsBuffer(_windowPtr, _pixelBuffer.Ptr, width, height,
                _pixelBuffer.RowBytes);

            _accessibility.Sync();
            SyncAcceptsFiles();
            _control.Sync();

            _paints++;

            if (_capturePath != null && _paints >= _capturePaints)
            {
                Capture();
            }
            else if (_capturePath != null)
            {
                RequestRepaint();
            }
        }

        private WindowPlacement _closedPlacement;

        private bool Notify(string title, string message)
        {
            string application = string.IsNullOrEmpty(_ixenSurface.Title) ? "Ixen" : _ixenSurface.Title;

            return LinuxApi.Notify(application, title ?? string.Empty, message ?? string.Empty) != 0;
        }

        private void ApplyPlacement(IxenSurfaceInitOptions options)
        {
            WindowPlacement placement = options.Placement;
            bool maximized = options.Maximized || (placement != null && placement.Maximized);

            if (placement != null
                && LinuxApi.SetWindowPlacement(_windowPtr, placement.X, placement.Y, placement.Width, placement.Height,
                    maximized ? 1 : 0) != 0)
            {
                return;
            }

            if (maximized)
            {
                LinuxApi.SetWindowPlacement(_windowPtr, 0, 0, 0, 0, 1);
            }
        }

        private WindowPlacement ReadPlacement()
        {
            if (_windowPtr == IntPtr.Zero)
            {
                return _closedPlacement;
            }

            var values = new int[5];

            return LinuxApi.GetWindowPlacement(_windowPtr, values) == 0
                ? null
                : new WindowPlacement(values[0], values[1], values[2], values[3], values[4] != 0);
        }

        private void ApplyStartState()
        {
            if (_ixenSurface.InitOptions.Topmost)
            {
                _control.Topmost = true;
            }
        }

        private void SyncAcceptsFiles()
        {
            bool wanted = _ixenSurface.AcceptsDrops;

            if (wanted == _acceptsFiles)
            {
                return;
            }

            _acceptsFiles = wanted;

            LinuxApi.SetWindowAcceptsFiles(_windowPtr, wanted ? 1 : 0);
        }

        private void OnDrop(int x, int y, string paths)
        {
            if (string.IsNullOrEmpty(paths))
            {
                return;
            }

            _host.PointerDrop(x, y, paths.Split(_dropSeparator, StringSplitOptions.RemoveEmptyEntries));
        }

        private int OnDrag(int kind, int x, int y, string paths)
        {
            if ((LinuxDragKind)kind == LinuxDragKind.Leave)
            {
                _host.PointerDragLeave();
                return 0;
            }

            if (string.IsNullOrEmpty(paths))
            {
                return 0;
            }

            return _host.PointerDragOver(x, y, paths.Split(_dropSeparator, StringSplitOptions.RemoveEmptyEntries)) ? 1 : 0;
        }

        private string _capturePath;
        private int _capturePaints;
        private int _paints;

        internal void CaptureAfter(string path, int paints)
        {
            _capturePath = path;
            _capturePaints = paints < 1 ? 1 : paints;
        }

        private void Capture()
        {
            string path = _capturePath;

            _capturePath = null;

            using (SKImage image = _surface?.Snapshot())
            {
                if (image != null)
                {
                    using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                    using (FileStream file = File.Create(path))
                    {
                        data.SaveTo(file);
                    }
                }
            }

            LinuxApi.CloseWindow(_windowPtr);
        }

        private SKSurface Surface(int width, int height)
        {
            if (_surface != null && width == _width && height == _height
                && _pixelBuffer.Ptr == _pixels)
            {
                return _surface;
            }

            _surface?.Dispose();

            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);

            _surface = SKSurface.Create(info, _pixelBuffer.Ptr, _pixelBuffer.RowBytes);
            _pixels = _pixelBuffer.Ptr;
            _width = width;
            _height = height;

            return _surface;
        }

        private void OnPointer(int kind, int x, int y, int button, int modifiers)
        {
            switch ((LinuxPointerKind)kind)
            {
                case LinuxPointerKind.Move:
                    _host.PointerMove(x, y);
                    break;

                case LinuxPointerKind.Down:
                    _host.PointerDown(x, y, ToButton(button), PointerKind.Mouse, 0, LinuxKeys.ToModifiers(modifiers));
                    break;

                case LinuxPointerKind.Up:
                    _host.PointerUp(x, y, ToButton(button), PointerKind.Mouse, 0, LinuxKeys.ToModifiers(modifiers));
                    break;

                case LinuxPointerKind.Leave:
                    _host.PointerLeave();
                    break;

                case LinuxPointerKind.CaptureLost:
                    _host.PointerCaptureLost();
                    break;
            }
        }

        private static PointerButton ToButton(int button)
        {
            switch ((LinuxPointerButton)button)
            {
                case LinuxPointerButton.Left:
                    return PointerButton.Left;

                case LinuxPointerButton.Middle:
                    return PointerButton.Middle;

                case LinuxPointerButton.Right:
                    return PointerButton.Right;

                default:
                    return PointerButton.None;
            }
        }

        private void OnKey(int kind, int keySymbol, int modifiers, int repeat)
        {
            switch ((LinuxKeyKind)kind)
            {
                case LinuxKeyKind.Down:
                    _host.KeyDown(LinuxKeys.ToKey(keySymbol), LinuxKeys.ToModifiers(modifiers),
                        repeat != 0);
                    break;

                case LinuxKeyKind.Up:
                    _host.KeyUp(LinuxKeys.ToKey(keySymbol), LinuxKeys.ToModifiers(modifiers));
                    break;
            }
        }

        private void OnText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _host.TextInput(text);
        }

        private void ReadPreferences()
        {
            _ixenSurface.ReducedMotion = LinuxApi.PrefersReducedMotion() != 0;
            _ixenSurface.HighContrast = LinuxApi.PrefersHighContrast() != 0;
            _ixenSurface.FontScale = LinuxApi.TextScale() / (float)PERCENT;
        }

        private void OnPreferences()
        {
            if (_capturePath != null)
            {
                return;
            }

            ReadPreferences();
            RequestRepaint();
        }

        private void OnWheel(int x, int y, int deltaX, int deltaY, int modifiers)
            => _host.PointerWheel(x, y, deltaX / WHEEL_DELTA, deltaY / WHEEL_DELTA,
                LinuxKeys.ToModifiers(modifiers));

        private void RequestRepaint() => LinuxApi.InvalidateWindow(_windowPtr);

        private bool CanPresent() => LinuxApi.IsWindowPresentable(_windowPtr) != 0;

        private void SetCursor(CursorKind kind, CursorImage image)
        {
            byte[] pixels = _cursorImages.Get(image);

            if (pixels != null && pixels.Length > 0)
            {
                LinuxApi.SetWindowCursorImage(_windowPtr, pixels, image.Bitmap.Width,
                    image.Bitmap.Height, image.HotspotX, image.HotspotY);

                return;
            }

            LinuxApi.SetWindowCursor(_windowPtr, LinuxCursors.ToNative(kind));
        }

        private void OnTitleChanged() => _ixenSurface.Post(ApplyTitle);

        private void ApplyTitle() => LinuxApi.SetWindowTitle(_windowPtr, _ixenSurface.Title ?? string.Empty);

        private void CloseNow()
        {
            if (_windowPtr != IntPtr.Zero)
            {
                LinuxApi.CloseWindow(_windowPtr);
            }
        }

        public void Dispose()
        {
            _ixenSurface.TitleChanged -= OnTitleChanged;
            _cursorImages.Clear();
            _surface?.Dispose();
            _surface = null;
            _pixelBuffer.Dispose();

            if (_windowPtr != IntPtr.Zero)
            {
                _closedPlacement = ReadPlacement();
                LinuxApi.DestroyWindow(_windowPtr);
                _windowPtr = IntPtr.Zero;
            }
        }
    }
}
