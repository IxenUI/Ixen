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

        internal MacWindowControl(Func<IntPtr> handle, Action close)
        {
            _handle = handle;
            _close = close;
        }

        public event EventHandler Changed
        {
            add { }
            remove { }
        }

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
            get => false;
            set
            {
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
    }
}
