using Ixen.Core.Input;
using Ixen.Core.UT.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System.Collections.Generic;

namespace Ixen.Core.UT.Rendering
{
    [TestClass]
    public class DamageTests
    {
        private const int WIDTH = 400;
        private const int HEIGHT = 300;

        private static readonly SKColor Scribble = new SKColor(255, 0, 255);

        private VisualElement _root;
        private VisualElement _near;
        private VisualElement _far;
        private IxenSurface _surface;
        private SKBitmap _bitmap;
        private SKCanvas _canvas;

        private static VisualElement Box(string name, float x, float y, string colour)
        {
            var box = new VisualElement { Name = name };

            box.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = x };
            box.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = y };
            box.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40 };
            box.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40 };
            box.Styles.Background = new BackgroundStyleDescriptor { Color = colour };

            return box;
        }

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _root.Styles.Background = new BackgroundStyleDescriptor { Color = "#101010" };

            _near = Box("near", 20, 20, "#4C6EF5");
            _far = Box("far", 300, 220, "#E8590C");

            _root.AddChildren(_near, _far);

            _surface = new IxenSurface(_root) { Styles = new StyleRegistry() };

            _bitmap = new SKBitmap(WIDTH, HEIGHT);
            _canvas = new SKCanvas(_bitmap);

            Frame();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _canvas?.Dispose();
            _bitmap?.Dispose();
        }

        private void Frame()
        {
            _surface.ComputeLayout(WIDTH, HEIGHT);
            _surface.Render(_canvas);
        }

        private void Mark(int x, int y)
        {
            _bitmap.SetPixel(x, y, Scribble);
        }

        private bool Survived(int x, int y) => _bitmap.GetPixel(x, y) == Scribble;

        [TestMethod]
        public void AVisualInvalidationRepaintsOnlyThatElement()
        {
            Mark(320, 240);
            Mark(200, 150);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsTrue(Survived(320, 240),
                "a repaint of one element must not touch the far corner - the pixel buffer keeps "
                + "the previous frame there, which is what makes clipping the render safe");
            Assert.IsTrue(Survived(200, 150), "nor the middle of the surface");
        }

        [TestMethod]
        public void TwoDistantRepaintsLeaveWhatLiesBetweenThemAlone()
        {
            Mark(200, 150);
            Mark(40, 260);

            _surface.InvalidateVisual(_near);
            _surface.InvalidateVisual(_far);
            Frame();

            Assert.IsTrue(Survived(200, 150),
                "a box in one corner and a box in the other do not repaint everything in between");
            Assert.IsTrue(Survived(40, 260), "nor the other corners of their bounding box");
        }

        [TestMethod]
        public void AFrameWithNothingChangedPaintsNothing()
        {
            Mark(30, 30);
            Mark(200, 150);

            Frame();

            Assert.IsTrue(Survived(30, 30), "the canvas keeps the last frame, and nothing on it is out of date");
            Assert.IsTrue(Survived(200, 150));
        }

        [TestMethod]
        public void ANewCanvasIsPaintedWhole()
        {
            using (var fresh = new SKBitmap(WIDTH, HEIGHT))
            using (var canvas = new SKCanvas(fresh))
            {
                fresh.SetPixel(30, 30, Scribble);

                _surface.ComputeLayout(WIDTH, HEIGHT);
                _surface.Render(canvas);

                Assert.AreNotEqual(Scribble, fresh.GetPixel(30, 30),
                    "a canvas that never received a frame has nothing to keep");
            }
        }

        [TestMethod]
        public void BothDistantElementsAreRepainted()
        {
            Mark(30, 30);
            Mark(310, 230);

            _surface.InvalidateVisual(_near);
            _surface.InvalidateVisual(_far);
            Frame();

            Assert.IsFalse(Survived(30, 30));
            Assert.IsFalse(Survived(310, 230));
        }

        [TestMethod]
        public void AScaledSurfaceClipsDistantRepaintsAtTheRightPixels()
        {
            using (var big = new SKBitmap(WIDTH * 2, HEIGHT * 2))
            using (var canvas = new SKCanvas(big))
            {
                _surface.Scale = 2;
                _surface.ComputeLayout(WIDTH * 2, HEIGHT * 2);
                _surface.Render(canvas);

                big.SetPixel(400, 300, Scribble);
                big.SetPixel(60, 60, Scribble);
                big.SetPixel(620, 460, Scribble);

                _surface.InvalidateVisual(_near);
                _surface.InvalidateVisual(_far);
                _surface.ComputeLayout(WIDTH * 2, HEIGHT * 2);
                _surface.Render(canvas);

                Assert.AreEqual(Scribble, big.GetPixel(400, 300), "the middle stays");
                Assert.AreNotEqual(Scribble, big.GetPixel(60, 60), "the near box is repainted at twice the size");
                Assert.AreNotEqual(Scribble, big.GetPixel(620, 460), "and so is the far one");
            }
        }

        private static bool InsidePainted(IxenSurface surface, int x, int y)
        {
            for (int index = 0; index < surface.PaintedCount; index++)
            {
                surface.PaintedRect(index, out int left, out int top, out int right, out int bottom);

                if (x >= left && x < right && y >= top && y < bottom)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertEveryTouchedPixelIsReported(IxenSurface surface, SKBitmap bitmap)
        {
            int touched = 0;

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    if (bitmap.GetPixel(x, y) == Scribble)
                    {
                        continue;
                    }

                    touched++;

                    Assert.IsTrue(InsidePainted(surface, x, y),
                        $"the pixel {x},{y} was repainted outside every rectangle the surface reported - "
                        + "a host copying only those would show a stale pixel there");
                }
            }

            Assert.IsTrue(touched > 0, "the frame repainted something");
        }

        [TestMethod]
        public void TheRectanglesReportedCoverEveryPixelTheFrameTouched()
        {
            _canvas.Clear(Scribble);

            _surface.InvalidateVisual(_near);
            _surface.InvalidateVisual(_far);
            Frame();

            Assert.AreEqual(2, _surface.PaintedCount, "two distant boxes, two rectangles");
            AssertEveryTouchedPixelIsReported(_surface, _bitmap);
        }

        [TestMethod]
        public void AndAtAFractionalScaleToo()
        {
            const float SCALE = 1.75f;
            int width = (int)(WIDTH * SCALE);
            int height = (int)(HEIGHT * SCALE);

            using (var big = new SKBitmap(width, height))
            using (var canvas = new SKCanvas(big))
            {
                _near.Styles.Left.Value = 20.3f;
                _near.Styles.Top.Value = 20.6f;

                _surface.Scale = SCALE;
                _surface.ComputeLayout(width, height);
                _surface.Render(canvas);

                canvas.Clear(Scribble);

                _surface.InvalidateVisual(_near);
                _surface.InvalidateVisual(_far);
                _surface.ComputeLayout(width, height);
                _surface.Render(canvas);

                Assert.AreEqual(2, _surface.PaintedCount);
                AssertEveryTouchedPixelIsReported(_surface, big);
            }
        }

        [TestMethod]
        public void AFrameThatPaintsNothingReportsNothingAndAWholeOneReportsTheWhole()
        {
            Frame();

            Assert.AreEqual(0, _surface.PaintedCount);

            using (var fresh = new SKBitmap(WIDTH, HEIGHT))
            using (var canvas = new SKCanvas(fresh))
            {
                _surface.ComputeLayout(WIDTH, HEIGHT);
                _surface.Render(canvas);

                Assert.AreEqual(IxenSurface.PAINTED_WHOLE, _surface.PaintedCount);
            }
        }

        [TestMethod]
        public void ManyScatteredRepaintsStillCoverEveryOne()
        {
            var boxes = new VisualElement[DamageRegion.MAX_RECTS + 8];

            for (int i = 0; i < boxes.Length; i++)
            {
                boxes[i] = Box("scattered" + i, 5 + i % 10 * 39, 5 + i / 10 * 59, "#2F9E44");
                boxes[i].Styles.Width.Value = 20;
                boxes[i].Styles.Height.Value = 20;
                _root.AddChild(boxes[i]);
            }

            Frame();

            for (int i = 0; i < boxes.Length; i++)
            {
                Mark(12 + i % 10 * 39, 12 + i / 10 * 59);
                _surface.InvalidateVisual(boxes[i]);
            }

            Frame();

            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.IsFalse(Survived(12 + i % 10 * 39, 12 + i / 10 * 59),
                    "more repaints than rectangles merge, and none is left out: box " + i);
            }
        }

        [TestMethod]
        public void AndTheElementItselfIsRepainted()
        {
            Mark(30, 30);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(30, 30),
                "the damaged element is inside the clip, so its own pixels are painted again");
        }

        [TestMethod]
        public void ABackendThatDoesNotKeepTheLastFrameRepaintsEverything()
        {
            _surface.PreservesFrame = false;

            Mark(320, 240);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(320, 240),
                "clipping the render to the damage is only safe while something keeps the pixels "
                + "outside it. A double-buffered GL swap chain does not: after the swap the back "
                + "buffer holds the frame before last, so a damaged frame would show two frames "
                + "alternating everywhere except the damaged rectangle.");
        }

        [TestMethod]
        public void AndItIsTheDefaultThatKeepsThemBecauseARasterBufferDoes()
        {
            Assert.IsTrue(_surface.PreservesFrame,
                "the pixel buffer the raster host blits from persists between frames, so the "
                + "default must stay true or damage rectangles buy nothing anywhere");
        }

        [TestMethod]
        public void AWholeSurfaceInvalidationStillRepaintsEverything()
        {
            Mark(320, 240);

            _surface.InvalidateVisual();
            Frame();

            Assert.IsFalse(Survived(320, 240),
                "the parameterless overload means the caller cannot say what changed, so it has "
                + "to mean the whole surface");
        }
        [TestMethod]
        public void ALayoutPassJoinsTheDamageAlreadyAccumulated()
        {
            Mark(320, 240);

            _surface.InvalidateVisual(_near);

            _near.Styles.Width.Value = 90;
            _near.InvalidateLayout();

            Frame();

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(100, 30),
                "the element grew from 40 wide to 90, and the band it grew into is painted");
            Assert.IsTrue(Survived(320, 240),
                "this test used to assert the opposite, because a layout pass forced the region "
                + "whole. It does not any more: a geometry change contributes the union of its "
                + "own old and new bounds, so the far element is left alone");
        }

        [TestMethod]
        public void ALayoutPassRepaintsWhatMovedAndNotTheRest()
        {
            Mark(320, 240);
            Mark(50, 30);

            _near.Styles.Width.Value = 60;
            _near.InvalidateLayout();
            Frame();

            Assert.IsFalse(Survived(50, 30),
                "what changed is repainted - that half has to hold first, because a damage "
                + "region that is too tight is a stale pixel and no figure in this repo could "
                + "catch one");
            Assert.IsTrue(Survived(320, 240),
                "and what did not change is not. Every frame that lays out used to repaint the "
                + "whole window - 0,039 ms against 1,193 on the demo, a factor of thirty, with "
                + "83% of the pixels unable to have changed");
        }

        [TestMethod]
        public void TwoDamagedElementsGiveTwoRectanglesNotTheirUnion()
        {
            Mark(200, 150);
            Mark(390, 10);

            _surface.InvalidateVisual(_near);
            _surface.InvalidateVisual(_far);
            Frame();

            Assert.IsTrue(Survived(200, 150),
                "the space between them is not repainted - one rectangle covering both used to repaint it");
            Assert.IsTrue(Survived(390, 10), "and the corner outside both is untouched");
        }

        [TestMethod]
        public void AShadowIsCoveredByTheDamage()
        {
            _near.Styles.BoxShadow = new BoxShadowStyleDescriptor();
            _near.Styles.BoxShadow.Shadows.Add(new Shadow
            {
                OffsetX = 0,
                OffsetY = 0,
                Blur = 20,
                Color = "#FF000000"
            });

            _near.Invalidate();
            Frame();

            Mark(12, 12);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(12, 12),
                "a shadow paints outside the element's bounds, so the damage is grown by its "
                + "reach - offset plus blur plus spread - or the falloff would be left stale");
        }

        [TestMethod]
        public void ADropShadowsOffsetIsCoveredByTheDamage()
        {
            _near.Styles.Filter = new FilterStyleDescriptor();
            _near.Styles.Filter.Operations.Add(new FilterOperation
            {
                Kind = FilterKind.DropShadow,
                Shadow = new Shadow
                {
                    OffsetX = 0,
                    OffsetY = 60,
                    Blur = 0,
                    Color = "#FF000000"
                }
            });

            _near.Invalidate();
            Frame();

            Mark(30, 100);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(30, 100),
                "the element is 40 tall at y 20, so a shadow offset by 60 lands at y 80 to 120 - "
                + "entirely outside its own bounds. The damage is grown by FilterChain.Margin, "
                + "which therefore has to count a drop shadow's offset and not only a blur");
        }

        [TestMethod]
        public void AnOuterBorderIsCoveredToo()
        {
            _near.Styles.Border = new BorderStyleDescriptor
            {
                Color = "#FFFFFF",
                Thickness = 8,
                Type = BorderType.Outer
            };

            _near.Invalidate();
            Frame();

            Assert.AreEqual(8f, _near.BorderOutsideLeft);
            Assert.AreEqual(28f, _near.X,
                "an outer border pushes the bounds inwards, so the stroke lives in 20..28");
            Assert.AreEqual(new SKColor(255, 255, 255), _bitmap.GetPixel(24, 48),
                "and the stroke really is painted there, so the next assertion is not vacuous");

            Mark(24, 48);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(24, 48),
                "an outer border is painted past the bounds, and the box model already knows how "
                + "far - BorderOutside on each side");
        }

        private static void Transform(VisualElement element, TransformKind kind, float x, float y)
        {
            element.Styles.Transform = new TransformStyleDescriptor();
            element.Styles.Transform.Operations.Add(new TransformOperation { Kind = kind, X = x, Y = y });
            element.Invalidate();
        }

        [TestMethod]
        public void ATransformedElementIsRepaintedWhereItIsDrawn()
        {
            Transform(_near, TransformKind.Translate, 250, 180);
            Frame();

            Mark(290, 220);
            Mark(40, 40);
            Mark(150, 120);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(290, 220), "the element is drawn at 270..310 x 200..240 now");
            Assert.IsTrue(Survived(40, 40), "its untransformed box is not where it paints");
            Assert.IsTrue(Survived(150, 120),
                "a transformed element used to damage its whole ancestor clip - here the viewport");
        }

        [TestMethod]
        public void ARotatedElementIsCoveredUpToItsCorners()
        {
            Transform(_near, TransformKind.Rotate, 45, 0);
            Frame();

            Mark(15, 40);
            Mark(120, 120);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(15, 40),
                "turned by 45 degrees about its centre, the 40 unit box reaches 11.7 on the left");
            Assert.IsTrue(Survived(120, 120), "and nothing far from it");
        }

        [TestMethod]
        public void ATransformOnAnAncestorMovesTheDamageOfItsDescendants()
        {
            Transform(_root, TransformKind.Translate, 100, 80);
            Frame();

            Mark(140, 120);
            Mark(40, 40);

            _surface.InvalidateVisual(_near);
            Frame();

            Assert.IsFalse(Survived(140, 120), "the root moves near to 120..160 x 100..140");
            Assert.IsTrue(Survived(40, 40), "where near would be without its ancestor's transform");
        }

        [TestMethod]
        public void ATransformAnimationRepaintsTheWayItTravelsAndLeavesNoGhost()
        {
            var scheduler = new FakeScheduler();
            _surface.Scheduler = scheduler;

            Transform(_near, TransformKind.Translate, 0, 0);
            _near.Styles.Transition = new TransitionStyleDescriptor();
            _near.Styles.Transition.Specs.Add(Ixen.Core.Visual.Styles.StyleIdentifier.TRANSFORM,
                new TransitionSpec { Duration = 160 });
            Frame();

            Transform(_near, TransformKind.Translate, 100, 0);
            Frame();

            Mark(200, 250);

            for (int tick = 0; tick < 20; tick++)
            {
                scheduler.FireAll();
                Frame();
            }

            Assert.AreEqual(new SKColor(0x10, 0x10, 0x10), _bitmap.GetPixel(30, 30),
                "where the box started is the root's ground again: each tick damages where the "
                + "box was drawn as well as where it is drawn now");
            Assert.AreEqual(new SKColor(0x4C, 0x6E, 0xF5), _bitmap.GetPixel(140, 40),
                "and the box is drawn where it ended");
            Assert.IsTrue(Survived(200, 250), "nothing outside its path was repainted");
        }

        [TestMethod]
        public void AnAnimationTickDamagesOnlyWhatIsAnimating()
        {
            var scheduler = new FakeScheduler();
            _surface.Scheduler = scheduler;

            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#4C6EF5" };
            _near.Styles.Transition = new TransitionStyleDescriptor();
            _near.Styles.Transition.Specs.Add(Ixen.Core.Visual.Styles.StyleIdentifier.BACKGROUND,
                new TransitionSpec { Duration = 160 });

            _near.Invalidate();
            Frame();

            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            _near.Invalidate();
            Frame();

            Mark(320, 240);

            scheduler.FireAll();
            Frame();

            Assert.IsTrue(Survived(320, 240),
                "the shared ticker used to ask for one repaint of the whole surface after every "
                + "batch, so one pulsing badge repainted the window sixty times a second");
        }

        [TestMethod]
        public void TheFirstFrameOfAllPaintsEverything()
        {
            var root = new VisualElement { Name = "root" };
            root.Styles.Background = new BackgroundStyleDescriptor { Color = "#207020" };

            var surface = new IxenSurface(root) { Styles = new StyleRegistry() };

            using (var bitmap = new SKBitmap(WIDTH, HEIGHT))
            using (var canvas = new SKCanvas(bitmap))
            {
                bitmap.SetPixel(320, 240, Scribble);

                surface.ComputeLayout(WIDTH, HEIGHT);
                surface.Render(canvas);

                Assert.AreNotEqual(Scribble, bitmap.GetPixel(320, 240),
                    "a fresh surface has nothing on screen to keep, so the region starts whole");
            }
        }

        private VisualElement Column(out VisualElement first, out VisualElement second,
            out VisualElement third, out IxenSurface surface)
        {
            var root = new VisualElement { Name = "column" };

            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            root.Styles.Background = new BackgroundStyleDescriptor { Color = "#101010" };

            first = Row("first", "#4C6EF5");
            second = Row("second", "#E8590C");
            third = Row("third", "#2F9E44");

            root.AddChildren(first, second, third);

            surface = new IxenSurface(root) { Styles = new StyleRegistry() };

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            return root;
        }

        private static VisualElement Row(string name, string colour)
        {
            var row = new VisualElement { Name = name };

            row.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            row.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40 };
            row.Styles.Background = new BackgroundStyleDescriptor { Color = colour };

            return row;
        }

        [TestMethod]
        public void AChangeOfColourRepaintsTheElementItChangedOn()
        {
            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            _near.Invalidate();

            Frame();

            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(30, 30),
                "the whole point of a tight damage region is that it still repaints what changed");
        }

        [TestMethod]
        public void AndNothingElse()
        {
            Mark(320, 240);

            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            _near.Invalidate();

            Frame();

            Assert.IsTrue(Survived(320, 240),
                "a style change on one element is a layout frame, and a layout frame used to "
                + "repaint the whole window - 0,039 ms against 1,193 on the demo");
        }

        [TestMethod]
        public void ChangingTheTextRepaintsTheElement()
        {
            _near.Styles.Color = new ColorStyleDescriptor { Value = "#FFFFFF" };
            _near.Styles.FontSize = new FontSizeStyleDescriptor { Value = 30 };
            _near.Invalidate();

            Frame();

            _near.Text = "IIII";

            Frame();

            bool inked = false;

            for (int x = 20; x < 60 && !inked; x++)
            {
                for (int y = 20; y < 60 && !inked; y++)
                {
                    inked = _bitmap.GetPixel(x, y) == new SKColor(255, 255, 255);
                }
            }

            Assert.IsTrue(inked, "a keystroke has to reach the pixels of the field it was typed in");
        }

        [TestMethod]
        public void AnElementThatGrewRepaintsBothItsOldAndItsNewBox()
        {
            _near.Styles.Width.Value = 200;
            _near.InvalidateLayout();

            Frame();

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(150, 30),
                "the new box is painted");

            _near.Styles.Width.Value = 40;
            _near.InvalidateLayout();

            Mark(150, 30);

            Frame();

            Assert.IsFalse(Survived(150, 30),
                "and shrinking has to repaint the band the element has just left, which is what "
                + "the union of the old and the new bounds is for");
        }

        [TestMethod]
        public void ASiblingThatMovedIsRepaintedAlthoughNobodyInvalidatedIt()
        {
            Column(out VisualElement first, out _, out _,
                out IxenSurface surface);

            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 50),
                "second starts at y 40, under a 40-tall first");

            first.Styles.Height.Value = 80;
            first.InvalidateLayout();

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(10, 50),
                "first is 80 tall now, so what used to be second's first row is first's");
            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 90),
                "and second moved down with it - nothing invalidated second, its CLIP moved, "
                + "which is the other half of the damage predicate");
        }

        [TestMethod]
        public void ARemovedElementLeavesNoGhost()
        {
            VisualElement root = Column(out VisualElement first, out _, out _,
                out IxenSurface surface);

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(10, 10));

            root.RemoveChild(first);

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 10),
                "an element that leaves the tree is walked by nothing afterwards, so the box it "
                + "used to paint has to be damaged on the way out - ElementDetached is where");
        }

        private VisualElement Scroller(float height, out VisualElement page,
            out IxenSurface surface)
        {
            var root = new VisualElement { Name = "root" };

            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            root.Styles.Background = new BackgroundStyleDescriptor { Color = "#101010" };

            page = new VisualElement { Name = "page", Scrollable = true };

            page.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            page.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = height };

            for (int index = 0; index < 12; index++)
            {
                page.AddChild(Row("row" + index, index % 2 == 0 ? "#4C6EF5" : "#E8590C"));
            }

            root.AddChild(page);

            surface = new IxenSurface(root) { Styles = new StyleRegistry() };

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            return root;
        }

        [TestMethod]
        public void ScrolledContentIsRepaintedWhereItMoved()
        {
            Scroller(280, out VisualElement page, out IxenSurface surface);

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(10, 10));

            page.ScrollBy(0, 40);

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 10),
                "a scroll moves every child, so every child's clip moved and every one of them "
                + "is repainted - a scroll is the interaction a stale pixel would show on first");
        }

        [TestMethod]
        public void AnAnimatedSizeRepaintsWhatItUncovers()
        {
            var scheduler = new FakeScheduler();

            Column(out VisualElement first, out _, out _, out IxenSurface surface);

            surface.Scheduler = scheduler;

            first.Styles.Transition = new TransitionStyleDescriptor();
            first.Styles.Transition.Specs.Add(Ixen.Core.Visual.Styles.StyleIdentifier.HEIGHT,
                new TransitionSpec { Duration = 160 });

            first.Invalidate();

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            first.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 90 };
            first.Invalidate();

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            for (int tick = 0; tick < 12; tick++)
            {
                scheduler.FireAll();
                surface.ComputeLayout(WIDTH, HEIGHT);
                surface.Render(_canvas);
            }

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(10, 80),
                "a height transition is a layout pass per tick, and each one has to repaint the "
                + "band the element grew into");
            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 100),
                "and the sibling it pushed down");
        }

        [TestMethod]
        public void AnElementScrolledOutOfViewLeavesNothingBehind()
        {
            Scroller(100, out VisualElement page, out IxenSurface surface);

            Assert.AreEqual(new SKColor(76, 110, 245), _bitmap.GetPixel(10, 10));

            page.ScrollBy(0, 200);

            surface.ComputeLayout(WIDTH, HEIGHT);
            surface.Render(_canvas);

            Assert.AreEqual(new SKColor(232, 89, 12), _bitmap.GetPixel(10, 10),
                "row 0 is off the top now and row 5 is at the top instead. Row 0's new clip is "
                + "void, so a damage walk that skips a void clip entirely would never repaint "
                + "the place it used to be - the OLD box has to be damaged even when the new "
                + "one is nothing");
        }

        [TestMethod]
        public void AChangeInsideABlurredSubtreeDamagesTheWholeBlur()
        {
            var blurred = new VisualElement { Name = "blurred" };

            blurred.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            blurred.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            blurred.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            blurred.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            blurred.Styles.Background = new BackgroundStyleDescriptor { Color = "#2E3138" };
            blurred.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            blurred.Styles.Filter = new FilterStyleDescriptor();
            blurred.Styles.Filter.Operations.Add(new FilterOperation
            {
                Kind = FilterKind.Blur,
                Value = 6
            });

            VisualElement chip = Box("chip", 10, 10, "#4C6EF5");

            blurred.AddChild(chip);
            _root.AddChild(blurred);

            Frame();

            Mark(260, 260);

            chip.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            chip.Invalidate();

            Frame();

            Assert.IsFalse(Survived(260, 260),
                "a filter is a SaveLayer, and Skia intersects that layer with whatever clip is "
                + "in force - so a blur computed inside a tight damage rectangle is computed "
                + "from a truncated source and differs near the cut. A change anywhere inside a "
                + "filtered subtree therefore damages the filtering ancestor whole.");
        }

        [TestMethod]
        public void ABackdropFilterIsRepaintedWheneverAnythingIsLaidOut()
        {
            var frosted = new VisualElement { Name = "frosted" };

            frosted.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            frosted.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            frosted.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            frosted.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            frosted.Styles.Background = new BackgroundStyleDescriptor { Color = "#3000FF00" };
            frosted.Styles.BackdropFilter = new BackdropFilterStyleDescriptor();
            frosted.Styles.BackdropFilter.Operations.Add(new FilterOperation
            {
                Kind = FilterKind.Blur,
                Value = 6
            });

            _root.AddChild(frosted);

            Frame();

            Mark(260, 260);

            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            _near.Invalidate();

            Frame();

            Assert.IsFalse(Survived(260, 260),
                "a backdrop reads what is already on the canvas, so it has to be recomputed "
                + "whenever anything at all moved - and its blur has the same truncation "
                + "problem as an ordinary filter. It is cheap to be conservative here because "
                + "a frame that lays out nothing never reaches the damage walk at all.");
        }

        [TestMethod]
        public void AColourChangeIsNotLostWhenSomethingElseMovedAsWell()
        {
            _near.Styles.Width.Value = 90;
            _near.InvalidateLayout();

            _far.Styles.Background = new BackgroundStyleDescriptor { Color = "#2F9E44" };
            _far.Invalidate();

            Frame();

            Assert.AreEqual(new SKColor(47, 158, 68), _bitmap.GetPixel(320, 240),
                "one element moved and another changed colour without moving. A region that is "
                + "EMPTY still repaints the whole surface, so a mark that is never set degrades "
                + "to a full frame and looks harmless - it is only once something else is "
                + "damaged that the missed element becomes a stale pixel. This is the shape "
                + "that discriminates.");
        }

        [TestMethod]
        public void AHiddenBackdropFilterCostsNothing()
        {
            var frosted = new VisualElement { Name = "frosted" };

            frosted.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            frosted.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 150 };
            frosted.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            frosted.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 120 };
            frosted.Styles.Background = new BackgroundStyleDescriptor { Color = "#3000FF00" };
            frosted.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Hidden };
            frosted.Styles.BackdropFilter = new BackdropFilterStyleDescriptor();
            frosted.Styles.BackdropFilter.Operations.Add(new FilterOperation
            {
                Kind = FilterKind.Blur,
                Value = 6
            });

            _root.AddChild(frosted);

            Frame();

            Mark(260, 260);

            _near.Styles.Background = new BackgroundStyleDescriptor { Color = "#E8590C" };
            _near.Invalidate();

            Frame();

            Assert.IsTrue(Survived(260, 260),
                "a closed dialog is HIDDEN rather than destroyed, so its frosted scrim is still "
                + "an element with a clip the size of the viewport. Repainting it unconditionally "
                + "is what a first cut of this did, and it cost the whole feature: a keystroke on "
                + "the demo still repainted the window because the Layers section's scrim asked "
                + "for it from a tab nobody was looking at.");
        }

        [TestMethod]
        public void TheRegionIsRoundedOutToWholePixelsAndThenGrownByOne()
        {
            var odd = new VisualElement { Name = "odd" };

            odd.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100.5f };
            odd.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100.5f };
            odd.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40.5f };
            odd.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40.5f };
            odd.Styles.Background = new BackgroundStyleDescriptor { Color = "#4C6EF5" };

            _root.AddChild(odd);

            Frame();

            Mark(100, 120);
            Mark(99, 120);

            _surface.InvalidateVisual(odd);
            Frame();

            Assert.IsFalse(Survived(100, 120),
                "the element starts at x 100,5, so the pixel at 100 is half covered. A rectangular "
                + "clip is NOT antialiased and Skia rounds it INWARDS, which drops that pixel "
                + "entirely - measured on the demo as 1248 stale pixels along the boundary of "
                + "one damage rectangle. The region is floored and ceilinged before it is "
                + "pushed.");
            Assert.IsFalse(Survived(99, 120),
                "and rounding alone still left 703 of them, because an antialiased edge bleeds "
                + "a pixel past the box it belongs to. The region is grown by one unit as well, "
                + "which takes it to one pixel over a seventy-frame run on the demo.");
        }

        private VisualElement Layer(Visibility visibility, float size)
        {
            var layer = Box("layer", 150, 100, "#2F9E44");

            layer.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Fixed };
            layer.Styles.Width.Value = size;
            layer.Styles.Height.Value = size;
            layer.Styles.Visibility = new VisibilityStyleDescriptor { Value = visibility };

            return layer;
        }

        [TestMethod]
        public void AnEmptyLayerBelowWhatChangedDoesNotRepaintTheWindow()
        {
            _near.AddChild(Layer(Visibility.Visible, 0));
            Frame();

            Mark(200, 150);

            _near.Invalidate();
            Frame();

            Assert.IsTrue(Survived(200, 150),
                "a tooltip is a layer of no size clipped to the viewport: it paints nothing, so a change "
                + "on its target repaints the target");
        }

        [TestMethod]
        public void NorDoesAHiddenLayerRepaintTheRoomItWouldTake()
        {
            VisualElement layer = Layer(Visibility.Hidden, 60);

            layer.AddChild(Box("inside", 18, 18, "#E8590C"));
            _near.AddChild(layer);
            Frame();

            Mark(72, 72);

            _near.Invalidate();
            Frame();

            Assert.IsTrue(Survived(72, 72), "neither the hidden layer nor what it holds is on screen");
        }

        [TestMethod]
        public void ALayerShownIsPaintedAndOneHiddenIsWipedAway()
        {
            VisualElement layer = Layer(Visibility.Hidden, 60);

            _near.AddChild(layer);
            Frame();

            SKColor ground = _bitmap.GetPixel(72, 72);

            layer.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Visible };
            layer.Invalidate();
            Frame();

            Assert.AreEqual(new SKColor(0x2F, 0x9E, 0x44), _bitmap.GetPixel(72, 72));
            Assert.AreNotEqual(ground, _bitmap.GetPixel(72, 72));

            layer.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Hidden };
            layer.Invalidate();
            Frame();

            Assert.AreEqual(ground, _bitmap.GetPixel(72, 72), "what it covered is painted again");
        }

        [TestMethod]
        public void PuttingTheSameChildrenBackRepaintsNothing()
        {
            Mark(200, 150);
            Mark(30, 30);

            _root.SpliceChildren(0, 2, new List<VisualElement> { _near, _far });
            Frame();

            Assert.IsTrue(Survived(200, 150),
                "a keyed loop splices its rows at every SetState: the same rows in the same order are no change");
            Assert.IsTrue(Survived(30, 30));
        }

        [TestMethod]
        public void PuttingThemBackInAnotherOrderDoesRepaint()
        {
            Mark(30, 30);

            _root.SpliceChildren(0, 2, new List<VisualElement> { _far, _near });
            Frame();

            Assert.IsFalse(Survived(30, 30), "the order is what decides who covers whom");
            Assert.AreSame(_far, _root.Children[0]);
        }
    }
}
