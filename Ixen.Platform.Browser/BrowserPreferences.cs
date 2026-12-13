using Ixen.Core;
using Ixen.Core.Visual.Classes;

namespace Ixen.Platform.Browser
{
    internal static class BrowserPreferences
    {
        private const int COLOR_COUNT = 7;

        internal static void Apply(IxenSurface surface)
        {
            string[] parts = (BrowserInterop.Preferences() ?? string.Empty).Split('|');

            if (parts.Length < 3)
            {
                return;
            }

            surface.ReducedMotion = parts[0] == "1";
            surface.HighContrast = parts[1] == "1" || parts[2] == "1";
            surface.SystemColors = PaletteOf(parts);
        }

        private static SystemPalette PaletteOf(string[] parts)
        {
            if (parts[2] != "1" || parts.Length < 3 + COLOR_COUNT)
            {
                return null;
            }

            var palette = new SystemPalette
            {
                Surface = parts[3],
                Text = parts[4],
                Control = parts[5],
                ControlText = parts[6],
                Accent = parts[7],
                AccentText = parts[8],
                Disabled = parts[9]
            };

            return palette.IsComplete ? palette : null;
        }
    }
}
