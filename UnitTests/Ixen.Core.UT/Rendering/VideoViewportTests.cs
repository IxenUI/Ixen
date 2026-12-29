using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System.Collections.Generic;

namespace Ixen.Core.UT.Rendering
{
    [TestClass]
    public class VideoViewportTests
    {
        private const int WIDTH = 200;
        private const int HEIGHT = 120;

        private VisualElement _root;
        private VisualElement _frame;
        private VideoViewport _video;
        private IxenSurface _surface;
        private SKBitmap _bitmap;
        private SKCanvas _canvas;
        private readonly List<VideoPlacement> _placements = new List<VideoPlacement>();

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _root.Styles.Background = new BackgroundStyleDescriptor { Color = "#000000" };

            _frame = new VisualElement { Name = "frame" };
            _frame.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _frame.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };
            _frame.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };
            _frame.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 180 };
            _frame.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100 };
            _frame.Styles.Background = new BackgroundStyleDescriptor { Color = "#0000FF" };

            _video = new VideoViewport { Name = "video" };
            _video.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _video.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 20 };
            _video.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };
            _video.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            _video.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 60 };
            _video.Styles.Background = new BackgroundStyleDescriptor { Color = "#FF0000" };
            _video.PlacementChanged += (sender, args) => _placements.Add(_video.Placement);

            _frame.AddChild(_video);
            _root.AddChild(_frame);

            _surface = new IxenSurface(_root) { Styles = new StyleRegistry() };

            _bitmap = new SKBitmap(WIDTH * 2, HEIGHT * 2);
            _canvas = new SKCanvas(_bitmap);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _canvas.Dispose();
            _bitmap.Dispose();
        }

        private void Frame(float scale = 1)
        {
            _surface.Scale = scale;
            _surface.ComputeLayout((int)(WIDTH * scale), (int)(HEIGHT * scale));
            _surface.Render(_canvas);
        }

        private SKColor At(int x, int y) => _bitmap.GetPixel(x, y);

        private static VisualElement Box(string color, float left, float top, float width, float height)
        {
            var box = new VisualElement();
            box.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = left };
            box.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = top };
            box.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = width };
            box.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = height };
            box.Styles.Background = new BackgroundStyleDescriptor { Color = color };
            return box;
        }

        [TestMethod]
        public void ItLeavesAHoleThroughItsOwnBackgroundAndEveryAncestors()
        {
            Frame();

            Assert.AreEqual(0, At(60, 50).Alpha, "inside the viewport nothing is left, not even its own red");
            Assert.AreEqual(new SKColor(0, 0, 255), At(25, 50), "the frame around it keeps its blue");
            Assert.AreEqual(new SKColor(0, 0, 0), At(5, 5), "the root keeps its black");
        }

        [TestMethod]
        public void WhatIsDrawnAfterItCoversTheHole()
        {
            _video.AddChild(Box("#00FF00", 0, 0, 30, 20));
            _frame.AddChild(Box("#FFFFFF", 100, 50, 30, 20));

            Frame();

            Assert.AreEqual(new SKColor(0, 255, 0), At(45, 25), "a child of the viewport is drawn over its hole");
            Assert.AreEqual(new SKColor(255, 255, 255), At(115, 65), "so is a sibling declared after it");
            Assert.AreEqual(0, At(90, 40).Alpha, "the rest of the hole stays open");
        }

        [TestMethod]
        public void ItsPlacementIsItsPaddingBoxInDevicePixels()
        {
            _video.Styles.Border = new BorderStyleDescriptor { Color = "#FFFFFF", Thickness = 2, Type = BorderType.Inner };

            Frame(2);

            Assert.AreEqual(new VideoPlacement(64, 44, 232, 112, true), _video.Placement,
                "(10 + 20 + 2) x 2, (10 + 10 + 2) x 2, (120 - 4) x 2, (60 - 4) x 2");
            Assert.AreEqual(1, _placements.Count);
            Assert.AreEqual(0, At(64, 44).Alpha, "the hole starts at that corner");
            Assert.AreEqual(0, At(295, 155).Alpha, "and ends at the other");
            Assert.AreEqual(new SKColor(255, 255, 255), At(63, 43), "the border around it is drawn");
            Assert.AreEqual(new SKColor(255, 255, 255), At(296, 156));
        }

        [TestMethod]
        public void ItSaysSoOnlyWhenThePlacementChanges()
        {
            Frame();
            Frame();
            _surface.InvalidateVisual(_video);
            Frame();

            Assert.AreEqual(1, _placements.Count, "a repaint that moves nothing says nothing");

            _video.Styles.Left.Value = 40;
            _video.InvalidateLayout();
            Frame();

            Assert.AreEqual(2, _placements.Count);
            Assert.AreEqual(new VideoPlacement(50, 20, 120, 60, true), _video.Placement);
        }

        [TestMethod]
        public void ADeviceScaleChangeMovesIt()
        {
            Frame();
            Frame(1.5f);

            Assert.AreEqual(new VideoPlacement(45, 30, 180, 90, true), _video.Placement);
        }

        [TestMethod]
        public void HiddenItIsReportedHiddenAndComesBack()
        {
            Frame();

            _frame.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Hidden };
            _frame.Invalidate();
            Frame();

            Assert.IsFalse(_video.Placement.IsVisible, "a hidden ancestor hides the video too");

            _frame.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Visible };
            _frame.Invalidate();
            Frame();

            Assert.AreEqual(new VideoPlacement(30, 20, 120, 60, true), _video.Placement);
            Assert.AreEqual(3, _placements.Count);
        }

        [TestMethod]
        public void RemovedItIsHiddenAtOnce()
        {
            Frame();

            _frame.RemoveChild(_video);

            Assert.IsFalse(_video.Placement.IsVisible, "no frame needed: the application can stop the video now");
            Assert.AreEqual(2, _placements.Count);

            Frame();

            Assert.AreEqual(2, _placements.Count, "a detached viewport is not followed any more");
        }
    }
}
