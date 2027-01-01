using Ixen.Core;
using Ixen.Core.Components;
using Ixen.Platform.Windows.NativeApi;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Windows
{
    internal sealed class WindowsWindowControl : IWindowControl
    {
        private const int SW_MAXIMIZE = 3;
        private const int SW_MINIMIZE = 6;
        private const int SW_RESTORE = 9;
        private const uint WM_CLOSE = 0x0010;

        private readonly Func<IntPtr> _handle;
        private readonly Func<WindowPlacement> _placement;
        private readonly WindowsTaskbar _taskbar;
        private readonly WindowsTray _tray;
        private readonly Action<bool> _visibility;
        private bool _maximized;
        private bool _topmost;
        private bool _fullScreen;
        private bool _syncedFullScreen;
        private long _windowedStyle;
        private WindowPlacement _windowedPlacement;
        private NativePlacement _windowed;
        private bool _visible = true;

        internal WindowsWindowControl(Func<IntPtr> handle, Func<WindowPlacement> placement, bool extends,
            WindowsTaskbar taskbar, WindowsTray tray, Action<bool> visibility)
        {
            _handle = handle;
            _placement = placement;
            _taskbar = taskbar;
            _tray = tray;
            _visibility = visibility;
            ExtendsIntoTitleBar = extends;
        }

        public TrayIcon Tray
        {
            get => _tray.Icon;
            set => _tray.Icon = value;
        }

        public bool Notify(string title, string message) => _tray.Notify(title, message);

        public bool IsVisible => IsWindowVisible(_handle());

        public void Hide()
        {
            ShowWindow(_handle(), SW_HIDE);
            _visibility(false);
            Sync();
        }

        public void Show()
        {
            IntPtr window = _handle();

            ShowWindow(window, IsIconic(window) ? SW_RESTORE : SW_SHOW);
            SetForegroundWindow(window);
            _visibility(true);
            Sync();
        }

        public WindowPlacement Placement => _fullScreen ? _windowedPlacement : _placement();

        public IReadOnlyList<Command> TaskbarButtons
        {
            get => _taskbar.Buttons;
            set => _taskbar.Buttons = value;
        }

        public void SetTaskbarProgress(TaskbarProgress state, double value) => _taskbar.SetProgress(state, value);

        public event EventHandler Changed;

        public IntPtr NativeHandle => _handle();

        public bool IsMaximized => IsZoomed(_handle());

        public bool ExtendsIntoTitleBar { get; }

        public bool Topmost
        {
            get => (GetWindowLongPtr(_handle(), GWL_EXSTYLE).ToInt64() & WS_EX_TOPMOST) != 0;
            set
            {
                if (value == Topmost)
                {
                    return;
                }

                SetWindowPos(_handle(), value ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

                Sync();
            }
        }

        public bool FullScreen
        {
            get => _fullScreen;
            set
            {
                if (value == _fullScreen)
                {
                    return;
                }

                if (value)
                {
                    EnterFullScreen();
                }
                else
                {
                    LeaveFullScreen();
                }

                Sync();
            }
        }

        private void EnterFullScreen()
        {
            IntPtr window = _handle();
            var monitor = new NativeMonitor { Size = Marshal.SizeOf<NativeMonitor>() };

            _windowed = new NativePlacement { Length = Marshal.SizeOf<NativePlacement>() };

            if (!GetWindowPlacement(window, ref _windowed)
                || !GetMonitorInfo(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST), ref monitor))
            {
                return;
            }

            _windowedPlacement = _placement();
            _windowedStyle = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
            _fullScreen = true;

            SetWindowLongPtr(window, GWL_STYLE, new IntPtr(_windowedStyle & ~WS_OVERLAPPEDWINDOW));
            SetWindowPos(window, IntPtr.Zero, monitor.Left, monitor.Top, monitor.Right - monitor.Left,
                monitor.Bottom - monitor.Top, SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
        }

        private void LeaveFullScreen()
        {
            IntPtr window = _handle();

            _fullScreen = false;

            SetWindowLongPtr(window, GWL_STYLE, new IntPtr(_windowedStyle));
            SetWindowPlacement(window, ref _windowed);
            SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
        }

        public void Minimize() => ShowWindow(_handle(), SW_MINIMIZE);

        public void Maximize() => ShowWindow(_handle(), SW_MAXIMIZE);

        public void Restore() => ShowWindow(_handle(), SW_RESTORE);

        public void Close() => PostMessage(_handle(), WM_CLOSE, new IntPtr((int)NativeCloseKind.Forced), IntPtr.Zero);

        public event EventHandler<WindowCloseEventArgs> CloseRequested;

        internal bool AllowsClose()
        {
            var args = new WindowCloseEventArgs();

            CloseRequested?.Invoke(this, args);

            return !args.Cancel;
        }

        internal void Sync()
        {
            bool maximized = IsMaximized;
            bool topmost = Topmost;
            bool visible = IsVisible;

            if (maximized == _maximized && topmost == _topmost && visible == _visible && _fullScreen == _syncedFullScreen)
            {
                return;
            }

            _maximized = maximized;
            _topmost = topmost;
            _visible = visible;
            _syncedFullScreen = _fullScreen;

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private const int SW_HIDE = 0;
        private const int SW_SHOW = 5;
        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const long WS_OVERLAPPEDWINDOW = 0x00CF0000;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);
        private const long WS_EX_TOPMOST = 0x00000008;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePlacement
        {
            public int Length;
            public int Flags;
            public int ShowCommand;
            public int MinimumX;
            public int MinimumY;
            public int MaximumX;
            public int MaximumY;
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMonitor
        {
            public int Size;
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int WorkLeft;
            public int WorkTop;
            public int WorkRight;
            public int WorkBottom;
            public int Flags;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowPlacement(IntPtr window, ref NativePlacement placement);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPlacement(IntPtr window, ref NativePlacement placement);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref NativeMonitor info);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height,
            uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    }
}
