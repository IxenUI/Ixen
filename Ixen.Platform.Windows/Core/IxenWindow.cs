using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Platform.Windows.Accessibility;
using Ixen.Platform.Windows.NativeApi;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Windows
{
    internal class IxenWindow : IDisposable
    {
        private IntPtr _windowPtr;

        private WindowRenderer _renderer;

        private readonly WindowApi.OnPaintCallBack _onPaint;
        private readonly WindowApi.OnPointerCallBack _onPointer;
        private readonly WindowApi.OnKeyCallBack _onKey;
        private readonly WindowApi.OnImeCallBack _onIme;
        private readonly WindowApi.OnWheelCallBack _onWheel;
        private readonly WindowApi.OnAccessibilityCallBack _onAccessibility;
        private readonly WindowApi.OnDropCallBack _onDrop;
        private readonly WindowApi.OnDragCallBack _onDrag;
        private readonly WindowApi.OnSuspendCallBack _onSuspend;
        private readonly WindowApi.OnSystemCallBack _onSystem;
        private readonly WindowApi.OnHitTestCallBack _onHitTest;
        private readonly WindowApi.OnTouchCallBack _onTouch;
        private readonly WindowApi.OnThumbButtonCallBack _onThumbButton;
        private readonly WindowsWindowControl _window;
        private readonly WindowsTaskbar _taskbar;
        private readonly WindowsTray _tray;
        private readonly WindowsIconCache _iconCache;
        private readonly WindowApi.OnTrayCallBack _onTray;
        private readonly WindowApi.OnCloseCallBack _onClose;

        private readonly UiaBridge _accessibility;
        private readonly NativeCursorImages _cursors = new();
        private readonly NativeIcons _icons = new();

        private IxenSurface _ixenSurface;
        private readonly IxenHost _host;

        public IxenWindow(IxenSurface ixenSurface)
        {
            _ixenSurface = ixenSurface;
            ReadPreferences();
            _host = new IxenHost(ixenSurface, RequestRepaint, new MessageScheduler(ixenSurface.Post), new WindowsClipboard(),
                SetCursor, new WindowsImageSource(), WakeWindow, CanPresent);

            IxenSynchronizationContext.Install(ixenSurface);

            _onPaint = OnPaint;
            _onPointer = OnPointer;
            _onKey = OnKey;
            _onIme = OnIme;
            _onWheel = OnWheel;
            _onAccessibility = OnAccessibility;
            _onDrop = OnDrop;
            _onDrag = OnDrag;
            _onSuspend = OnSuspend;
            _onSystem = OnSystem;
            _onHitTest = OnHitTest;
            _onTouch = OnTouch;
            _onThumbButton = OnThumbButton;
            _onTray = OnTray;
            _onClose = OnClose;
            _windowPtr = WindowApi.CreateWindow(_ixenSurface.Title ?? string.Empty, _ixenSurface.InitOptions.Width, _ixenSurface.InitOptions.Height);

            if (_windowPtr == IntPtr.Zero)
            {
                throw new Exception("Could not initialize WIN32 Window");
            }

            _ixenSurface.TitleChanged += OnTitleChanged;

            if (_ixenSurface.Files == null)
            {
                _ixenSurface.Files = new WindowsFilePicker(() => _windowPtr);
            }

            _iconCache = new WindowsIconCache(() => _ixenSurface.ImageSource ?? new WindowsImageSource());
            _taskbar = new WindowsTaskbar(_windowPtr, _iconCache, _ixenSurface.Post);
            _tray = new WindowsTray(_windowPtr, _iconCache, () => _window.Show());
            _window = new WindowsWindowControl(() => WindowApi.GetWindowHandle(_windowPtr), ReadPlacement,
                _ixenSurface.InitOptions.ExtendIntoTitleBar, _taskbar, _tray,
                visible => _ixenSurface.Presentable = visible && CanPresent());
            ApplyStyle(_ixenSurface.InitOptions);
            ApplyPlacement(_ixenSurface.InitOptions);
            _ixenSurface.Window = _window;

            if (_ixenSurface.InitOptions.Topmost)
            {
                _ixenSurface.Post(() => _window.Topmost = true);
            }

            if (_ixenSurface.InitOptions.ExtendIntoTitleBar)
            {
                WindowApi.RegisterHitTestCallBack(_windowPtr, _onHitTest);
                WindowApi.SetWindowExtended(_windowPtr, 1);
            }

            SetIcon(_ixenSurface.InitOptions.Icon);

            _renderer = ixenSurface.InitOptions.PreferGpu
                ? GpuWindowRenderer.TryCreate(_windowPtr) ?? (WindowRenderer)new RasterWindowRenderer(_windowPtr)
                : new RasterWindowRenderer(_windowPtr);

            _ixenSurface.PreservesFrame = _renderer.PreservesFrame;

            _accessibility = new UiaBridge(_ixenSurface,
                () => WindowApi.GetWindowHandle(_windowPtr));
        }

        public int Show()
        {
            WindowApi.RegisterPaintCallBack(_windowPtr, _onPaint);
            WindowApi.RegisterPointerCallBack(_windowPtr, _onPointer);
            WindowApi.RegisterKeyCallBack(_windowPtr, _onKey);
            WindowApi.RegisterImeCallBack(_windowPtr, _onIme);
            WindowApi.RegisterWheelCallBack(_windowPtr, _onWheel);
            WindowApi.RegisterAccessibilityCallBack(_windowPtr, _onAccessibility);
            WindowApi.RegisterDropCallBack(_windowPtr, _onDrop);
            WindowApi.RegisterDragCallBack(_windowPtr, _onDrag);
            WindowApi.RegisterSuspendCallBack(_windowPtr, _onSuspend);
            WindowApi.RegisterSystemCallBack(_windowPtr, _onSystem);
            WindowApi.RegisterTouchCallBack(_windowPtr, _onTouch);
            WindowApi.RegisterThumbButtonCallBack(_windowPtr, _onThumbButton);
            WindowApi.RegisterTrayCallBack(_windowPtr, _onTray);
            WindowApi.RegisterCloseCallBack(_windowPtr, _onClose);

            return WindowApi.ShowWindow(_windowPtr);
        }

        private void OnThumbButton(int id) => _taskbar.Clicked(id);

        private void OnTray(int kind, int x, int y) => _tray.Raised(kind, x, y);

        private int OnClose() => _host.AllowsClose(_window.AllowsClose) ? 1 : 0;

        private int OnHitTest(int x, int y)
        {
            switch (_ixenSurface.WindowAreaAt(x, y))
            {
                case WindowArea.Caption:
                    return (int)NativeWindowArea.Caption;
                case WindowArea.Maximize:
                    return (int)NativeWindowArea.Maximize;
                default:
                    return (int)NativeWindowArea.Client;
            }
        }

        private const float WHEEL_DELTA = 120f;

        private void OnWheel(int x, int y, int deltaX, int deltaY, int modifiers)
            => _host.PointerWheel(x, y, deltaX / WHEEL_DELTA, deltaY / WHEEL_DELTA,
                NativeKeys.ToModifiers(modifiers));

        private void OnIme(int kind, string text, int caret)
        {
            switch ((NativeImeKind)kind)
            {
                case NativeImeKind.Update:
                    _host.Composition(text, caret);
                    break;

                case NativeImeKind.Commit:
                    _host.CommitComposition(text);
                    break;

                case NativeImeKind.Cancel:
                    _host.CancelComposition();
                    break;
            }
        }

        private readonly HashSet<int> _handledDown = new HashSet<int>();

        private int OnKey(int kind, int keyCode, int modifiers, int repeat)
        {
            switch ((NativeKeyKind)kind)
            {
                case NativeKeyKind.Down:
                    bool handled = _host.KeyDown(NativeKeys.ToKey(keyCode), NativeKeys.ToModifiers(modifiers),
                        repeat != 0);

                    if (handled)
                    {
                        _handledDown.Add(keyCode);
                    }

                    return handled ? 1 : 0;

                case NativeKeyKind.Up:
                    _host.KeyUp(NativeKeys.ToKey(keyCode), NativeKeys.ToModifiers(modifiers));

                    return _handledDown.Remove(keyCode) ? 1 : 0;

                case NativeKeyKind.Char:
                    OnChar(keyCode);
                    return 1;

                default:
                    return 0;
            }
        }

        private void OnChar(int keyCode)
        {
            _host.TextInput(((char)keyCode).ToString());
        }

        private void RequestRepaint()
            => WindowApi.InvalidateWindow(_windowPtr);

        private void WakeWindow()
            => WindowApi.WakeWindow(_windowPtr);

        private void SetCursor(Ixen.Core.Visual.Styles.Descriptors.CursorKind kind, CursorImage image)
        {
            IntPtr handle = _cursors.Get(image);

            if (handle != IntPtr.Zero)
            {
                WindowApi.SetWindowCursorHandle(_windowPtr, handle);

                return;
            }

            WindowApi.SetWindowCursor(_windowPtr, NativeCursors.ToNative(kind));
        }

        private void ReadPreferences()
        {
            _ixenSurface.ReducedMotion = SystemPreferences.PrefersReducedMotion();
            _ixenSurface.FontScale = SystemPreferences.TextScale();
            _ixenSurface.HighContrast = SystemPreferences.PrefersHighContrast();
            _ixenSurface.SystemColors = SystemPreferences.SystemColors();
        }

        private void OnSystem(int kind)
        {
            switch ((NativeSystemChange)kind)
            {
                case NativeSystemChange.Preferences:
                    ReadPreferences();
                    RequestRepaint();
                    break;

                case NativeSystemChange.Dpi:
                    SetIcon(_ixenSurface.InitOptions.Icon);
                    _taskbar.DpiChanged();
                    _tray.DpiChanged();
                    break;

                case NativeSystemChange.Taskbar:
                    _taskbar.Ready();
                    break;

                case NativeSystemChange.Wake:
                    _host.RunPosted();
                    break;
            }
        }

        private void SetIcon(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            using (Stream stream = new WindowsImageSource().Open(name))
            {
                if (stream == null)
                {
                    return;
                }

                using (SKBitmap bitmap = SKBitmap.Decode(stream))
                {
                    _icons.Apply(WindowApi.GetWindowHandle(_windowPtr), bitmap, WindowApi.GetWindowDpi(_windowPtr));
                }
            }
        }

        private void OnTouch(int kind, int x, int y, int id)
        {
            switch ((NativePointerKind)kind)
            {
                case NativePointerKind.Move:
                    _host.PointerMove(x, y, PointerKind.Touch, id);
                    break;

                case NativePointerKind.Down:
                    _host.PointerDown(x, y, PointerButton.Left, PointerKind.Touch, id, HeldModifiers());
                    break;

                case NativePointerKind.Up:
                    _host.PointerUp(x, y, PointerButton.Left, PointerKind.Touch, id, HeldModifiers());
                    break;

                case NativePointerKind.CaptureLost:
                    _host.PointerCaptureLost();
                    break;
            }
        }

        private void OnPointer(int kind, int x, int y, int button)
        {
            switch ((NativePointerKind)kind)
            {
                case NativePointerKind.Move:
                    _host.PointerMove(x, y);
                    break;

                case NativePointerKind.Down:
                    _host.PointerDown(x, y, ToButton(button), PointerKind.Mouse, 0, HeldModifiers());
                    break;

                case NativePointerKind.Up:
                    _host.PointerUp(x, y, ToButton(button), PointerKind.Mouse, 0, HeldModifiers());
                    break;

                case NativePointerKind.Leave:
                    _host.PointerLeave();
                    break;

                case NativePointerKind.CaptureLost:
                    _host.PointerCaptureLost();
                    break;
            }
        }

        private static PointerButton ToButton(int button)
        {
            switch ((NativePointerButton)button)
            {
                case NativePointerButton.Left:
                    return PointerButton.Left;

                case NativePointerButton.Middle:
                    return PointerButton.Middle;

                case NativePointerButton.Right:
                    return PointerButton.Right;

                default:
                    return PointerButton.None;
            }
        }

        private const float DEFAULT_DPI = 96f;

        private bool CanPresent()
        {
            IntPtr window = WindowApi.GetWindowHandle(_windowPtr);

            return !IsIconic(window) && IsWindowVisible(window);
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int virtualKey);

        private static bool Held(int virtualKey) => GetKeyState(virtualKey) < 0;

        private static KeyModifiers HeldModifiers()
        {
            KeyModifiers modifiers = KeyModifiers.None;

            if (Held(VK_SHIFT))
            {
                modifiers |= KeyModifiers.Shift;
            }

            if (Held(VK_CONTROL))
            {
                modifiers |= KeyModifiers.Control;
            }

            if (Held(VK_MENU))
            {
                modifiers |= KeyModifiers.Alt;
            }

            if (Held(VK_LWIN) || Held(VK_RWIN))
            {
                modifiers |= KeyModifiers.Meta;
            }

            return modifiers;
        }

        private static readonly char[] _dropSeparator = { '\n' };

        private void OnDrop(int x, int y, string paths)
        {
            if (string.IsNullOrEmpty(paths))
            {
                return;
            }

            _host.PointerDrop(x, y, paths.Split(_dropSeparator));
        }

        private int OnDrag(int kind, int x, int y, string paths)
        {
            if ((NativeDragKind)kind == NativeDragKind.Leave)
            {
                _host.PointerDragLeave();
                return 0;
            }

            if (string.IsNullOrEmpty(paths))
            {
                return 0;
            }

            return _host.PointerDragOver(x, y, paths.Split(_dropSeparator)) ? 1 : 0;
        }

        private void OnSuspend() => _host.ReleaseCaches();

        private bool _acceptsFiles;

        private void SyncAcceptsFiles()
        {
            bool wanted = _ixenSurface.AcceptsDrops;

            if (wanted == _acceptsFiles)
            {
                return;
            }

            _acceptsFiles = wanted;

            WindowApi.SetWindowAcceptsFiles(_windowPtr, wanted ? 1 : 0);
        }

        private void OnPaint(int width, int height)
        {
            _ixenSurface.Presentable = CanPresent();
            _ixenSurface.Scale = WindowApi.GetWindowDpi(_windowPtr) / DEFAULT_DPI;
            _window.Sync();

            Render(width, height);

            _accessibility.Sync();
            SyncAcceptsFiles();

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

        private void Render(int width, int height)
        {
            _renderer.Paint(width, height, canvas => _host.Paint(canvas, width, height));

            if (_renderer.Alive)
            {
                return;
            }

            _renderer.Dispose();
            _renderer = new RasterWindowRenderer(_windowPtr);
            _ixenSurface.PreservesFrame = _renderer.PreservesFrame;

            _renderer.Paint(width, height, canvas => _host.Paint(canvas, width, height));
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

            using SKImage image = _renderer.Snapshot();

            if (image != null)
            {
                using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
                using FileStream file = File.Create(path);

                data.SaveTo(file);
            }

            PostMessage(WindowApi.GetWindowHandle(_windowPtr), WM_CLOSE, new IntPtr((int)NativeCloseKind.Forced),
                IntPtr.Zero);
        }

        private const uint WM_CLOSE = 0x0010;

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        private IntPtr OnAccessibility(IntPtr wParam, IntPtr lParam)
            => _accessibility.Answer(wParam, lParam);

        internal string Backend => _renderer.Backend;

        private WindowPlacement _closedPlacement;
        private bool _disposed;

        private void ApplyStyle(IxenSurfaceInitOptions options)
        {
            NativeWindowStyle flags = 0;

            if (options.Borderless)
            {
                flags |= NativeWindowStyle.Borderless;
            }

            if (!options.Resizable)
            {
                flags |= NativeWindowStyle.FixedSize;
            }

            if (!options.ShowInTaskbar)
            {
                flags |= NativeWindowStyle.NoTaskbar;
            }

            if (options.CenterOnScreen)
            {
                flags |= NativeWindowStyle.Centered;
            }

            if (flags != 0)
            {
                WindowApi.SetWindowStyle(_windowPtr, (int)flags);
            }
        }

        private void ApplyPlacement(IxenSurfaceInitOptions options)
        {
            WindowPlacement placement = options.Placement;
            bool maximized = options.Maximized || (placement != null && placement.Maximized);

            if (placement != null
                && WindowApi.SetWindowPlacement(_windowPtr, placement.X, placement.Y, placement.Width, placement.Height,
                    maximized ? 1 : 0) != 0)
            {
                return;
            }

            WindowApi.SetWindowPlacement(_windowPtr, 0, 0, 0, 0, maximized ? 1 : 0);
        }

        private WindowPlacement ReadPlacement()
        {
            if (_disposed)
            {
                return _closedPlacement;
            }

            var values = new int[5];

            return WindowApi.GetWindowPlacement(_windowPtr, values) == 0
                ? null
                : new WindowPlacement(values[0], values[1], values[2], values[3], values[4] != 0);
        }

        private void OnTitleChanged() => _ixenSurface.Post(ApplyTitle);

        private void ApplyTitle() => WindowApi.SetWindowTitle(_windowPtr, _ixenSurface.Title ?? string.Empty);

        public void Dispose()
        {
            _closedPlacement = ReadPlacement();
            _disposed = true;

            _ixenSurface.TitleChanged -= OnTitleChanged;
            _renderer.Dispose();
            _cursors.Dispose();
            _icons.Dispose();
            _taskbar.Dispose();
            _tray.Dispose();
            _iconCache.Dispose();

            WindowApi.DestroyWindow(_windowPtr);
        }
    }
}
