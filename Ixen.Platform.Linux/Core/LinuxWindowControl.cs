using Ixen.Core;
using Ixen.Core.Components;
using Ixen.Platform.Linux.NativeApi;
using System;
using System.Collections.Generic;

namespace Ixen.Platform.Linux
{
    internal sealed class LinuxWindowControl : IWindowControl
    {
        private readonly Func<IntPtr> _handle;
        private readonly Func<WindowPlacement> _placement;
        private readonly Action _close;
        private readonly Func<string, string, bool> _notify;

        private LinuxWindowState _state;

        internal LinuxWindowControl(Func<IntPtr> handle, Func<WindowPlacement> placement, Action close,
            Func<string, string, bool> notify)
        {
            _handle = handle;
            _placement = placement;
            _close = close;
            _notify = notify;
        }

        public event EventHandler Changed;

        public IntPtr NativeHandle => _handle();

        public bool IsMaximized => (_state & LinuxWindowState.Maximized) != 0;

        public bool ExtendsIntoTitleBar => false;

        public bool Topmost
        {
            get => (_state & LinuxWindowState.Topmost) != 0;
            set
            {
                Send(value ? LinuxWindowCommand.Topmost : LinuxWindowCommand.NotTopmost);
            }
        }

        public bool FullScreen
        {
            get => (_state & LinuxWindowState.FullScreen) != 0;
            set
            {
                if (value != FullScreen)
                {
                    Send(value ? LinuxWindowCommand.FullScreen : LinuxWindowCommand.NotFullScreen);
                }
            }
        }

        public WindowPlacement Placement => _placement();

        public IReadOnlyList<Command> TaskbarButtons { get; set; } = Array.Empty<Command>();

        public void SetTaskbarProgress(TaskbarProgress state, double value)
        {
        }

        public TrayIcon Tray { get; set; }

        public bool Notify(string title, string message) => _notify(title, message);

        public bool IsVisible => (_state & LinuxWindowState.Hidden) == 0;

        public void Hide() => Send(LinuxWindowCommand.Hide);

        public void Show() => Send(LinuxWindowCommand.Show);

        public void Minimize() => Send(LinuxWindowCommand.Minimize);

        public void Maximize() => Send(LinuxWindowCommand.Maximize);

        public void Restore() => Send(LinuxWindowCommand.Restore);

        public void Close() => _close();

        public event EventHandler<WindowCloseEventArgs> CloseRequested;

        internal bool AllowsClose()
        {
            var args = new WindowCloseEventArgs();

            CloseRequested?.Invoke(this, args);

            return !args.Cancel;
        }

        internal void Sync()
        {
            IntPtr window = _handle();

            if (window == IntPtr.Zero)
            {
                return;
            }

            var state = (LinuxWindowState)LinuxApi.GetWindowState(window) & ~LinuxWindowState.Minimized;

            if (state == _state)
            {
                return;
            }

            _state = state;

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Send(LinuxWindowCommand command)
        {
            IntPtr window = _handle();

            if (window == IntPtr.Zero)
            {
                return;
            }

            LinuxApi.SetWindowState(window, (int)command);

            Sync();
        }
    }
}
