using Ixen.Core.Visual;
using System.IO;
using System.Reflection;

namespace Ixen.Platform.Browser
{
    internal static class BrowserFonts
    {
        internal const string FAMILY = "DejaVu Sans";

        private static readonly string[] _resources =
        {
            "Ixen.Platform.Browser.DejaVuSans.ttf",
            "Ixen.Platform.Browser.DejaVuSans-Bold.ttf"
        };

        internal static void RegisterDefault()
        {
            if (Fonts.IsRegistered(FAMILY))
            {
                return;
            }

            Assembly assembly = typeof(BrowserFonts).Assembly;

            foreach (string resource in _resources)
            {
                using (Stream stream = assembly.GetManifestResourceStream(resource))
                {
                    if (stream != null)
                    {
                        Fonts.Register(stream, FAMILY);
                    }
                }
            }

            if (Fonts.DefaultFamily == null)
            {
                Fonts.DefaultFamily = FAMILY;
            }
        }
    }
}
