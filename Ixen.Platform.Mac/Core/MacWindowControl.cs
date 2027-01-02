using Ixen.Core;
using Ixen.Core.Components;
using System;
using System.Collections.Generic;

namespace Ixen.Platform.Mac
{
    internal sealed class MacWindowControl : IWindowControl
    {
        private readonly Func<IntPtr> _handle;
        private readonly Action _close;
        private readonly Func<IntPtr, bool> _readFullScreen;
        private readonly Action<IntPtr, bool> _writeFullScreen;

        private bool _fullScreen;

        internal MacWindowControl(Func<IntPtr> handle, Action close, Func<IntPtr, bool> readFullScreen,
            Action<IntPtr, bool> writeFullScreen)
        {
            _handle = handle;
            _close = close;
            _readFullScreen = readFullScreen;
            _writeFullScreen = writeFullScreen;
        }

        public event EventHandler Changed;

        public IntPtr NativeHandle => _handle();

        public bool IsMaximized => false;

        public bool ExtendsIntoTitleBar => false;

        public bool Topmost
        {
            get => false;
            set { }
        }

        public bool FullScreen
        {
            get => _fullScreen;
            set
            {
                IntPtr window = _handle();

                if (window == IntPtr.Zero || value == _fullScreen)
                {
                    return;
                }

                _writeFullScreen(window, value);
            }
        }

        public WindowPlacement Placement => null;

        public IReadOnlyList<Command> TaskbarButtons { get; set; } = Array.Empty<Command>();

        public void SetTaskbarProgress(TaskbarProgress state, double value)
        {
        }

        public TrayIcon Tray { get; set; }

        public bool Notify(string title, string message) => false;

        public bool IsVisible => true;

        public void Hide()
        {
        }

        public void Show()
        {
        }

        public void Minimize()
        {
        }

        public void Maximize()
        {
        }

        public void Restore()
        {
        }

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

            bool fullScreen = _readFullScreen(window);

            if (fullScreen == _fullScreen)
            {
                return;
            }

            _fullScreen = fullScreen;

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
