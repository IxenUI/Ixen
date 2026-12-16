using SkiaSharp;

namespace Ixen.Core.Rendering
{
    internal sealed class ScaledTile
    {
        internal SKImage Image { get; }
        internal float Scale { get; }
        internal float StepX { get; }
        internal float StepY { get; }
        internal long Bytes { get; }

        internal ScaledTile(SKImage image, float scale, float stepX, float stepY)
        {
            Image = image;
            Scale = scale;
            StepX = stepX;
            StepY = stepY;
            Bytes = (long)image.Info.BytesSize;
        }
    }
}
