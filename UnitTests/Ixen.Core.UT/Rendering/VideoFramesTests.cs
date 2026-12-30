using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System;
using System.Runtime.InteropServices;

namespace Ixen.Core.UT.Rendering
{
    [TestClass]
    public class VideoFramesTests
    {
        private const int WIDTH = 200;
        private const int HEIGHT = 120;

        private VisualElement _root;
        private VideoViewport _video;
        private IxenSurface _surface;
        private SKBitmap _bitmap;
        private SKCanvas _canvas;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _root.Styles.Background = new BackgroundStyleDescriptor { Color = "#0000FF" };

            _video = new VideoViewport { Name = "video" };
            _video.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 20 };
            _video.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };
            _video.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            _video.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 60 };
            _video.Styles.Background = new BackgroundStyleDescriptor { Color = "#FF00FF" };

            _root.AddChild(_video);

            _surface = new IxenSurface(_root) { Styles = new StyleRegistry() };
            _bitmap = new SKBitmap(WIDTH, HEIGHT);
            _canvas = new SKCanvas(_bitmap);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _video.Frames.Clear();
            _canvas.Dispose();
            _bitmap.Dispose();
        }

        private void Frame()
        {
            _surface.ComputeLayout(WIDTH, HEIGHT);
            _surface.Render(_canvas);
        }

        private SKColor At(int x, int y) => _bitmap.GetPixel(x, y);

        private int Write(byte red, byte green, byte blue) => Write(red, green, blue, out IntPtr _);

        private int Write(byte red, byte green, byte blue, out IntPtr pixels)
        {
            VideoFrames frames = _video.Frames;
            int frame = frames.Acquire(out pixels);
            var row = new byte[frames.Stride];

            for (int x = 0; x < frames.Width; x++)
            {
                row[x * 4] = blue;
                row[x * 4 + 1] = green;
                row[x * 4 + 2] = red;
                row[x * 4 + 3] = 255;
            }

            for (int y = 0; y < frames.Height; y++)
            {
                Marshal.Copy(row, 0, pixels + y * frames.Stride, row.Length);
            }

            return frame;
        }

        [TestMethod]
        public void APresentedFrameFillsTheViewportKeepingItsShape()
        {
            Frame();
            _video.Frames.Configure(40, 10);
            _video.Frames.Present(Write(0, 255, 0));
            Frame();

            Assert.AreEqual(new SKColor(0, 255, 0), At(80, 40), "a 4:1 picture in a 2:1 box spans its width");
            Assert.AreEqual(new SKColor(0, 255, 0), At(22, 40));
            Assert.AreEqual(new SKColor(0, 0, 0), At(80, 14), "and leaves black bands above");
            Assert.AreEqual(new SKColor(0, 0, 0), At(80, 66), "and below");
            Assert.AreEqual(new SKColor(0, 0, 255), At(10, 40), "outside the viewport nothing changes");
        }

        [TestMethod]
        public void RowsPastTheVisibleHeightAreNeverDrawn()
        {
            VideoFrames frames = _video.Frames;

            frames.Configure(40, 30, 40, 10);

            int frame = Write(0, 255, 0, out IntPtr pixels);
            var red = new byte[frames.Stride];

            for (int x = 0; x < frames.Width; x++)
            {
                red[x * 4 + 2] = 255;
                red[x * 4 + 3] = 255;
            }

            for (int y = 10; y < 30; y++)
            {
                Marshal.Copy(red, 0, pixels + y * frames.Stride, red.Length);
            }

            frames.Present(frame);
            Frame();

            Assert.AreEqual(new SKColor(0, 255, 0), At(80, 40), "the visible 40x10 spans the box's width, 30 high");
            Assert.AreEqual(new SKColor(0, 255, 0), At(80, 53), "down to its last row");
            Assert.AreEqual(new SKColor(0, 0, 0), At(80, 60), "the rows past it stay out of the band below");
        }

        [TestMethod]
        public void AHeldFrameStaysOnScreenUntilTheNextFormatShowsOne()
        {
            VideoFrames frames = _video.Frames;

            frames.Configure(40, 20);
            frames.Present(Write(255, 0, 0));
            Frame();
            frames.Hold();
            frames.Present(Write(0, 255, 0));
            Frame();

            Assert.AreEqual(new SKColor(0, 255, 0), At(80, 40), "the old format keeps playing until it stops");

            frames.Clear();
            frames.Configure(20, 10);
            Frame();

            Assert.AreEqual(new SKColor(255, 0, 0), At(80, 40), "the held frame bridges the new format");

            frames.Present(Write(0, 0, 255));
            Frame();

            Assert.AreEqual(new SKColor(0, 0, 255), At(80, 40), "until a frame of the new format arrives");
        }

        [TestMethod]
        public void WithNoFramePresentedItIsStillAHole()
        {
            _video.Frames.Configure(40, 20);
            Write(0, 255, 0);
            Frame();

            Assert.AreEqual(0, At(80, 40).Alpha, "acquired but never presented");
            Assert.IsFalse(_video.Frames.HasFrame);
        }

        [TestMethod]
        public void ANewFrameRepaintsOnlyTheViewport()
        {
            _video.Frames.Configure(40, 20);
            _video.Frames.Present(Write(255, 0, 0));
            Frame();
            Frame();

            _video.Frames.Present(Write(0, 255, 0));
            Frame();

            Assert.AreEqual(new SKColor(0, 255, 0), At(80, 40), "the newest frame is shown");
            Assert.AreEqual(1, _surface.PaintedCount, "one rectangle was repainted");

            _surface.PaintedRect(0, out int left, out int top, out int right, out int bottom);

            Assert.IsTrue(left >= 15 && top >= 5 && right <= 145 && bottom <= 75,
                $"and it is the viewport's ({left}, {top}, {right}, {bottom}), not the window");
        }

        [TestMethod]
        public void OnlyTheLastOfSeveralFramesIsShown()
        {
            _video.Frames.Configure(40, 20);
            _video.Frames.Present(Write(255, 0, 0));
            _video.Frames.Present(Write(0, 255, 0));
            _video.Frames.Present(Write(255, 255, 255));
            Frame();

            Assert.AreEqual(new SKColor(255, 255, 255), At(80, 40));
        }

        [TestMethod]
        public void TheFrameOnScreenIsNeverHandedOutForWriting()
        {
            _video.Frames.Configure(40, 20);
            int shown = Write(255, 0, 0);
            _video.Frames.Present(shown);
            Frame();

            for (int attempt = 0; attempt < 10; attempt++)
            {
                Assert.AreNotEqual(shown, _video.Frames.Acquire(out IntPtr _), "a writer never overwrites what is drawn");
            }

            Frame();

            Assert.AreEqual(new SKColor(255, 0, 0), At(80, 40));
        }

        [TestMethod]
        public void AFrameWaitingToBeShownIsGivenUpBeforeOneBeingWritten()
        {
            _video.Frames.Configure(40, 20);
            _video.Frames.Present(Write(255, 0, 0));
            Frame();

            int first = Write(0, 0, 255);
            int second = Write(0, 0, 255);
            int ready = Write(0, 255, 0);

            _video.Frames.Present(ready);

            int next = _video.Frames.Acquire(out IntPtr _);

            Assert.AreEqual(ready, next, "a late writer drops the waiting frame, not one still being written");
            Assert.AreNotEqual(first, next);
            Assert.AreNotEqual(second, next);
        }

        [TestMethod]
        public void AFrameOfTheViewportsDeviceSizeIsCopiedPixelForPixel()
        {
            _video.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 21 };
            _surface.Scale = 1.25f;

            using (var bitmap = new SKBitmap(250, 150))
            using (var canvas = new SKCanvas(bitmap))
            {
                _surface.ComputeLayout(250, 150);

                VideoFrames frames = _video.Frames;

                frames.Configure(150, 75);

                int frame = frames.Acquire(out IntPtr pixels);
                var row = new byte[frames.Stride];

                for (int x = 0; x < frames.Width; x++)
                {
                    byte value = x % 2 == 0 ? (byte)255 : (byte)0;

                    row[x * 4] = value;
                    row[x * 4 + 1] = value;
                    row[x * 4 + 2] = value;
                    row[x * 4 + 3] = 255;
                }

                for (int y = 0; y < frames.Height; y++)
                {
                    Marshal.Copy(row, 0, pixels + y * frames.Stride, row.Length);
                }

                frames.Present(frame);
                _surface.ComputeLayout(250, 150);
                _surface.Render(canvas);

                Assert.AreEqual(new SKColor(255, 255, 255), bitmap.GetPixel(40, 50), "column 14 of the frame, untouched");
                Assert.AreEqual(new SKColor(0, 0, 0), bitmap.GetPixel(41, 50), "column 15, not blended with its neighbours");
            }
        }

        [TestMethod]
        public void ClearingGivesTheHoleBack()
        {
            _video.Frames.Configure(40, 20);
            _video.Frames.Present(Write(0, 255, 0));
            Frame();

            _video.Frames.Clear();
            Frame();

            Assert.AreEqual(0, At(80, 40).Alpha);
            Assert.AreEqual(-1, _video.Frames.Acquire(out IntPtr _), "nothing to write into until configured again");
        }
    }
}
