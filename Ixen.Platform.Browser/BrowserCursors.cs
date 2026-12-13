using Ixen.Core;
using Ixen.Core.Visual.Styles.Descriptors;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace Ixen.Platform.Browser
{
    internal static class BrowserCursors
    {
        private static readonly Dictionary<CursorImage, string> _pictures = new Dictionary<CursorImage, string>();

        internal static string Css(CursorKind kind, CursorImage image)
        {
            if (kind == CursorKind.Image && image?.Bitmap != null)
            {
                return Picture(image) ?? "default";
            }

            switch (kind)
            {
                case CursorKind.Hand:
                    return "pointer";
                case CursorKind.Text:
                    return "text";
                case CursorKind.Wait:
                    return "wait";
                case CursorKind.Progress:
                    return "progress";
                case CursorKind.Crosshair:
                    return "crosshair";
                case CursorKind.ResizeHorizontal:
                    return "ew-resize";
                case CursorKind.ResizeVertical:
                    return "ns-resize";
                case CursorKind.ResizeDiagonalUp:
                    return "nesw-resize";
                case CursorKind.ResizeDiagonalDown:
                    return "nwse-resize";
                case CursorKind.Move:
                    return "move";
                case CursorKind.NotAllowed:
                case CursorKind.NoDrop:
                    return "not-allowed";
                case CursorKind.Drop:
                    return "copy";
                case CursorKind.Help:
                    return "help";
                case CursorKind.Hidden:
                    return "none";
                default:
                    return "default";
            }
        }

        private static string Picture(CursorImage image)
        {
            if (_pictures.TryGetValue(image, out string css))
            {
                return css;
            }

            using (SKData png = image.Bitmap.Encode(SKEncodedImageFormat.Png, 100))
            {
                if (png == null)
                {
                    return null;
                }

                int x = Math.Max(0, Math.Min(image.HotspotX, image.Bitmap.Width - 1));
                int y = Math.Max(0, Math.Min(image.HotspotY, image.Bitmap.Height - 1));

                css = "url(data:image/png;base64," + Convert.ToBase64String(png.ToArray()) + ") " + x + " " + y + ", default";
            }

            _pictures[image] = css;

            return css;
        }
    }
}
