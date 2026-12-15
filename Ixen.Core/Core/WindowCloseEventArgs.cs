using System;

namespace Ixen.Core
{
    public sealed class WindowCloseEventArgs : EventArgs
    {
        public bool Cancel { get; set; }
    }
}
