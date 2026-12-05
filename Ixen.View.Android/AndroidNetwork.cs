using Android.App;
using Android.Content;
using Android.Net;
using Ixen.Core;
using System;

[assembly: UsesPermission(Android.Manifest.Permission.AccessNetworkState)]

namespace Ixen.View.Android
{
    internal sealed class AndroidNetwork : INetworkWatch
    {
        private sealed class Callback : ConnectivityManager.NetworkCallback
        {
            private readonly AndroidNetwork _owner;

            internal Callback(AndroidNetwork owner)
            {
                _owner = owner;
            }

            public override void OnAvailable(Network network) => _owner.Signal();

            public override void OnLost(Network network) => _owner.Signal();

            public override void OnCapabilitiesChanged(Network network, NetworkCapabilities capabilities) => _owner.Signal();
        }

        private readonly ConnectivityManager _manager;
        private Connectivity _connectivity;
        private Callback _callback;
        private bool _attached;

        internal AndroidNetwork(Context context)
        {
            _manager = context?.GetSystemService(Context.ConnectivityService) as ConnectivityManager;
        }

        public bool IsOnline()
        {
            if (_manager == null)
            {
                return true;
            }

            if (OperatingSystem.IsAndroidVersionAtLeast(23))
            {
                Network active = _manager.ActiveNetwork;
                NetworkCapabilities capabilities = active == null ? null : _manager.GetNetworkCapabilities(active);

                return capabilities != null && capabilities.HasCapability(NetCapability.Internet);
            }

            if (!OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                return _manager.ActiveNetworkInfo?.IsConnected == true;
            }

            return true;
        }

        public void Watch(Connectivity connectivity)
        {
            _connectivity = connectivity;
            Sync();
        }

        internal void Attach()
        {
            _attached = true;

            if (Sync())
            {
                Signal();
            }
        }

        internal void Detach()
        {
            _attached = false;
            Sync();
        }

        private void Signal() => _connectivity?.Signal();

        private bool Sync()
        {
            bool wanted = _attached && _connectivity != null && _manager != null;

            if (wanted == (_callback != null))
            {
                return false;
            }

            if (!wanted)
            {
                try
                {
                    _manager.UnregisterNetworkCallback(_callback);
                }
                catch (Java.Lang.IllegalArgumentException)
                {
                }

                _callback = null;
                return false;
            }

            var callback = new Callback(this);

            try
            {
                if (OperatingSystem.IsAndroidVersionAtLeast(24))
                {
                    _manager.RegisterDefaultNetworkCallback(callback);
                }
                else
                {
                    _manager.RegisterNetworkCallback(
                        new NetworkRequest.Builder().AddCapability(NetCapability.Internet).Build(), callback);
                }
            }
            catch (Java.Lang.SecurityException)
            {
                return false;
            }

            _callback = callback;
            return true;
        }
    }
}
