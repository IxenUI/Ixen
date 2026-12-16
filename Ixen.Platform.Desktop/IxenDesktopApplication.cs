using Ixen.Core;
using System;
using System.Runtime.InteropServices;

namespace Ixen.Platform.Desktop
{
    public static class IxenDesktopApplication
    {
        private static readonly IDesktopHost _host = FindHost();

        public static string Backend => _host?.Backend;

        public static IImageSource DefaultImageSource() => Host().CreateImageSource();

        public static SingleInstance ClaimInstance(string name, string[] args, Action<string[]> received)
            => SingleInstance.Claim(name, args, received);

        public static int CreateWindow(IxenSurface surface) => Host().CreateWindow(surface);

        public static int CaptureWindow(IxenSurface surface, string path, int paints = 2)
            => Host().CaptureWindow(surface, path, paints);

        private static IDesktopHost FindHost()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return new WindowsDesktopHost();
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return new MacDesktopHost();
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return new LinuxDesktopHost();
            }

            return null;
        }

        private static IDesktopHost Host() => _host ?? throw new PlatformNotSupportedException(
            $"Ixen has no desktop host for {RuntimeInformation.OSDescription}. Windows, macOS "
                + "and Linux are the three that exist.");
    }
}
