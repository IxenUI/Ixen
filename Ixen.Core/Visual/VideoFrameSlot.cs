using SkiaSharp;
using System;

namespace Ixen.Core.Visual
{
    internal sealed class VideoFrameSlot
    {
        public IntPtr Pixels;
        public SKBitmap Bitmap;
        public VideoFrameState State;
        public long Sequence;
    }
}
