using Ixen.Core.Rendering;
using SkiaSharp;
using System;
using System.Runtime.InteropServices;

namespace Ixen.Core.Visual
{
    public sealed class VideoFrames
    {
        private const int SLOT_COUNT = 4;
        private const int BYTES_PER_PIXEL = 4;

        private readonly object _lock = new object();
        private readonly VideoViewport _owner;
        private readonly VideoFrameSlot[] _slots = new VideoFrameSlot[SLOT_COUNT];
        private readonly Action _repaint;
        private long _sequence;
        private bool _repaintPosted;
        private int _shown = -1;
        private int _ready = -1;
        private SKImage _held;
        private int _heldVisibleWidth;
        private int _heldVisibleHeight;
        private int _format;
        private int _heldFormat;

        internal VideoFrames(VideoViewport owner)
        {
            _owner = owner;
            _repaint = Repaint;

            for (int index = 0; index < SLOT_COUNT; index++)
            {
                _slots[index] = new VideoFrameSlot();
            }
        }

        ~VideoFrames()
        {
            for (int index = 0; index < SLOT_COUNT; index++)
            {
                if (_slots[index].Pixels != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_slots[index].Pixels);
                }
            }
        }

        public int Width { get; private set; }

        public int Height { get; private set; }

        public int VisibleWidth { get; private set; }

        public int VisibleHeight { get; private set; }

        public int Stride => Width * BYTES_PER_PIXEL;

        public bool HasFrame
        {
            get
            {
                lock (_lock)
                {
                    return _shown >= 0 || _ready >= 0;
                }
            }
        }

        public int Configure(int width, int height) => Configure(width, height, width, height);

        public int Configure(int width, int height, int visibleWidth, int visibleHeight)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), $"A frame of {width}x{height} holds no pixel.");
            }

            lock (_lock)
            {
                Release();

                _format++;
                Width = width;
                Height = height;
                VisibleWidth = visibleWidth > 0 && visibleWidth <= width ? visibleWidth : width;
                VisibleHeight = visibleHeight > 0 && visibleHeight <= height ? visibleHeight : height;

                var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);

                for (int index = 0; index < SLOT_COUNT; index++)
                {
                    VideoFrameSlot slot = _slots[index];

                    slot.Pixels = Marshal.AllocHGlobal(Stride * height);
                    slot.Bitmap = new SKBitmap();
                    slot.Bitmap.InstallPixels(info, slot.Pixels, Stride);
                    slot.State = VideoFrameState.Free;
                }
            }

            return Stride;
        }

        public int Acquire(out IntPtr pixels)
        {
            lock (_lock)
            {
                int chosen = Choose();

                if (chosen < 0)
                {
                    pixels = IntPtr.Zero;
                    return -1;
                }

                if (chosen == _ready)
                {
                    _ready = -1;
                }

                VideoFrameSlot slot = _slots[chosen];

                slot.State = VideoFrameState.Writing;
                slot.Sequence = ++_sequence;
                pixels = slot.Pixels;

                return chosen;
            }
        }

        public void Present(int frame)
        {
            lock (_lock)
            {
                if (frame < 0 || frame >= SLOT_COUNT || _slots[frame].State != VideoFrameState.Writing)
                {
                    return;
                }

                if (_ready >= 0)
                {
                    _slots[_ready].State = VideoFrameState.Free;
                }

                _slots[frame].State = VideoFrameState.Ready;
                _ready = frame;

                if (_repaintPosted)
                {
                    return;
                }

                _repaintPosted = true;
            }

            IElementHost host = _owner.Host;

            if (host == null)
            {
                lock (_lock)
                {
                    _repaintPosted = false;
                }

                return;
            }

            host.Post(_repaint);
        }

        public void Hold()
        {
            lock (_lock)
            {
                int last = _ready >= 0 ? _ready : _shown;

                if (last < 0)
                {
                    return;
                }

                SKBitmap bitmap = _slots[last].Bitmap;

                _held?.Dispose();
                _held = SKImage.FromPixelCopy(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes);
                _heldFormat = _format;
                _heldVisibleWidth = VisibleWidth;
                _heldVisibleHeight = VisibleHeight;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                Release();
                Width = 0;
                Height = 0;
            }

            _owner.Host?.Post(_repaint);
        }

        internal bool Draw(SKCanvas canvas, float width, float height, SKSamplingOptions sampling)
        {
            lock (_lock)
            {
                if (_ready >= 0)
                {
                    if (_shown >= 0)
                    {
                        _slots[_shown].State = VideoFrameState.Free;
                    }

                    _shown = _ready;
                    _ready = -1;
                    _slots[_shown].State = VideoFrameState.Shown;
                    _slots[_shown].Bitmap.NotifyPixelsChanged();
                }

                if (_shown >= 0)
                {
                    if (_held != null && _heldFormat != _format)
                    {
                        _held.Dispose();
                        _held = null;
                    }

                    SKRect target = Fit(canvas, width, height, VisibleWidth, VisibleHeight, Width, Height);

                    canvas.DrawBitmap(_slots[_shown].Bitmap, target, sampling);
                    canvas.Restore();

                    return true;
                }

                if (_held != null)
                {
                    SKRect target = Fit(canvas, width, height, _heldVisibleWidth, _heldVisibleHeight, _held.Width, _held.Height);

                    canvas.DrawImage(_held, target, sampling);
                    canvas.Restore();

                    return true;
                }

                return false;
            }
        }

        private static SKRect Fit(SKCanvas canvas, float width, float height, int visibleWidth, int visibleHeight,
            int frameWidth, int frameHeight)
        {
            float fit = Math.Min(width / visibleWidth, height / visibleHeight);
            float shownWidth = visibleWidth * fit;
            float shownHeight = visibleHeight * fit;
            float left = (width - shownWidth) / 2;
            float top = (height - shownHeight) / 2;

            canvas.Clear(SKColors.Black);
            canvas.Save();
            canvas.ClipRect(new SKRect(left, top, left + shownWidth, top + shownHeight));

            return new SKRect(left, top, left + frameWidth * fit, top + frameHeight * fit);
        }

        private int Choose()
        {
            if (Width == 0)
            {
                return -1;
            }

            int oldestWriting = -1;

            for (int index = 0; index < SLOT_COUNT; index++)
            {
                VideoFrameSlot slot = _slots[index];

                if (slot.State == VideoFrameState.Free)
                {
                    return index;
                }

                if (slot.State == VideoFrameState.Writing
                    && (oldestWriting < 0 || slot.Sequence < _slots[oldestWriting].Sequence))
                {
                    oldestWriting = index;
                }
            }

            return _ready >= 0 ? _ready : oldestWriting;
        }

        private void Repaint()
        {
            lock (_lock)
            {
                _repaintPosted = false;
            }

            _owner.Host?.InvalidateVisual(_owner);
        }

        private void Release()
        {
            for (int index = 0; index < SLOT_COUNT; index++)
            {
                VideoFrameSlot slot = _slots[index];

                slot.Bitmap?.Dispose();
                slot.Bitmap = null;

                if (slot.Pixels != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(slot.Pixels);
                    slot.Pixels = IntPtr.Zero;
                }

                slot.State = VideoFrameState.Free;
            }

            _shown = -1;
            _ready = -1;
        }
    }
}
