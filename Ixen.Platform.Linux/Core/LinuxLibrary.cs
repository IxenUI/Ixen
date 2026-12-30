using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Linux
{
    internal static class LinuxLibrary
    {
        internal const string DESKTOP = "libixen";
        internal const string SCREEN = "libixen-screen";

        private static readonly object _lock = new object();
        private static bool _registered;

        [ThreadStatic]
        private static bool _resolving;

        public static void Register()
        {
            lock (_lock)
            {
                if (_registered)
                {
                    return;
                }

                NativeLibrary.SetDllImportResolver(typeof(LinuxLibrary).Assembly, Resolve);
                _registered = true;
            }
        }

        internal static string[] Order(string backend, string wayland, string display)
        {
            if (string.Equals(backend, "drm", StringComparison.OrdinalIgnoreCase))
            {
                return new[] { SCREEN, DESKTOP };
            }

            if (string.IsNullOrEmpty(backend) && string.IsNullOrEmpty(wayland) && string.IsNullOrEmpty(display))
            {
                return new[] { SCREEN, DESKTOP };
            }

            return new[] { DESKTOP, SCREEN };
        }

        private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? path)
        {
            if (name != DESKTOP || _resolving)
            {
                return IntPtr.Zero;
            }

            string[] order = Order(Environment.GetEnvironmentVariable("IXEN_BACKEND"),
                Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"),
                Environment.GetEnvironmentVariable("DISPLAY"));

            _resolving = true;

            try
            {
                foreach (string candidate in order)
                {
                    if (NativeLibrary.TryLoad(candidate, assembly, path, out IntPtr handle))
                    {
                        return handle;
                    }
                }
            }
            finally
            {
                _resolving = false;
            }

            return IntPtr.Zero;
        }
    }
}
