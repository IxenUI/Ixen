using Ixen.Core;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserNetwork : INetworkWatch
    {
        private Connectivity _connectivity;
        private bool _watching;

        public bool IsOnline() => BrowserInterop.IsOnline();

        public void Watch(Connectivity connectivity)
        {
            _connectivity = connectivity;

            if (!_watching)
            {
                _watching = true;
                BrowserInterop.WatchNetwork();
            }
        }

        internal void Changed() => _connectivity?.Signal();
    }
}
