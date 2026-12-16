using Ixen.Core.Rendering;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System;
using System.IO;

namespace Ixen.Core.UT.Rendering
{
    [TestClass]
    public class BackgroundTileTests
    {
        private const int SIDE = 600;
        private const float SCALE = 1.3f;

        private sealed class OneImage : IImageSource
        {
            internal byte[] Bytes;

            public Stream Open(string name) => new MemoryStream(Bytes);
        }

        private static byte[] Halves(int width, int height, SKColor left, SKColor right)
        {
            using (var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul)))
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        bitmap.SetPixel(x, y, x < width / 2 ? left : right);
                    }
                }

                using (SKImage image = SKImage.FromBitmap(bitmap))
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                {
                    return data.ToArray();
                }
            }
        }

        private static IxenSurface Surface(byte[] image, out VisualElement panel, float scale = SCALE)
        {
            var root = new VisualElement { Name = "root" };

            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            root.Styles.Background = new BackgroundStyleDescriptor { Color = "#FFFFFF" };

            panel = new VisualElement { Name = "panel" };
            panel.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = SIDE };
            panel.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = SIDE };
            panel.Styles.Background = new BackgroundStyleDescriptor { ImageUrl = "tile.png", RepeatX = true, RepeatY = true };
            root.AddChild(panel);

            return new IxenSurface(root)
            {
                Styles = new StyleRegistry(),
                ImageSource = new OneImage { Bytes = image },
                Scale = scale
            };
        }

        private static SKBitmap Draw(IxenSurface surface)
        {
            surface.ComputeLayout(SIDE, SIDE);

            return surface.RenderToBitmap();
        }

        private static void AssertHalves(SKBitmap drawn, int tile, float scale, float shift = 0)
        {
            for (int column = 1; (column + 1) * tile * scale + shift < SIDE; column++)
            {
                int left = (int)((column + 0.25f) * tile * scale + shift);
                int right = (int)((column + 0.75f) * tile * scale + shift);

                Assert.IsTrue(drawn.GetPixel(left, 300).Red > 0xC0, $"tile {column} starts red, at {left}");
                Assert.IsTrue(drawn.GetPixel(right, 300).Blue > 0xC0, $"tile {column} ends blue, at {right}");
            }
        }

        [TestMethod]
        public void TilesKeepTheirPeriodAllTheWayAcrossAtAFractionalScale()
        {
            foreach (int tile in new[] { 21, 151 })
            {
                using (SKBitmap drawn = Draw(Surface(Halves(tile, 17, SKColors.Red, SKColors.Blue), out _)))
                {
                    AssertHalves(drawn, tile, SCALE);
                }
            }
        }

        [TestMethod]
        public void TheTwentiethTileHasNotDriftedByAPixel()
        {
            using (SKBitmap drawn = Draw(Surface(Halves(21, 17, SKColors.Red, SKColors.Blue), out _)))
            {
                int edge = (int)Math.Round(20 * 21 * SCALE);

                Assert.IsTrue(drawn.GetPixel(edge - 2, 300).Blue > 0xC0, "the nineteenth ends where it should");
                Assert.IsTrue(drawn.GetPixel(edge + 1, 300).Red > 0xC0, "and the twentieth starts there");
            }
        }

        [TestMethod]
        public void TranslucentTilesNeitherOverlapNorLeaveAGap()
        {
            var half = new SKColor(0xFF, 0, 0, 0x80);

            using (SKBitmap drawn = Draw(Surface(Halves(151, 133, half, half), out _)))
            {
                SKColor first = drawn.GetPixel(40, 40);

                for (int at = 0; at < SIDE - 2; at++)
                {
                    Assert.AreEqual(first, drawn.GetPixel(at, 40), $"a seam at x {at}");
                    Assert.AreEqual(first, drawn.GetPixel(40, at), $"a seam at y {at}");
                }
            }
        }

        [TestMethod]
        public void TheOffsetOfTheLayerMovesTheTiles()
        {
            IxenSurface surface = Surface(Halves(60, 60, SKColors.Red, SKColors.Blue), out VisualElement panel);

            panel.Styles.Background.First.OffsetX = 20;
            panel.Styles.Background.First.PositionX = 0;

            using (SKBitmap drawn = Draw(surface))
            {
                AssertHalves(drawn, 60, SCALE, 20 * SCALE);
                Assert.IsTrue(drawn.GetPixel(13, 300).Blue > 0xC0, "the tile cut by the left edge shows its end");
            }
        }

        [TestMethod]
        public void AScaledElementStretchesItsTiles()
        {
            IxenSurface surface = Surface(Halves(40, 40, SKColors.Red, SKColors.Blue), out VisualElement panel, 1);
            var transform = new TransformStyleDescriptor();

            transform.Operations.Add(new TransformOperation { Kind = TransformKind.Scale, X = 2, Y = 2 });
            panel.Styles.Transform = transform;
            panel.Styles.TransformOrigin = new TransformOriginStyleDescriptor { X = 0, Y = 0 };

            using (SKBitmap drawn = Draw(surface))
            {
                AssertHalves(drawn, 80, 1);
            }
        }

        [TestMethod]
        public void AChangeOfScaleDrawsTheTilesAgain()
        {
            IxenSurface surface = Surface(Halves(60, 60, SKColors.Red, SKColors.Blue), out _);

            Draw(surface).Dispose();
            surface.Scale = 2;

            using (SKBitmap drawn = Draw(surface))
            {
                AssertHalves(drawn, 60, 2);
            }
        }

        [TestMethod]
        public void TheScaledTileIsCountedAndGivenBack()
        {
            var store = new ImageStore { Source = new OneImage { Bytes = Halves(200, 200, SKColors.Red, SKColors.Blue) } };

            store.GetTile("tile.png");

            long before = store.Bytes;

            Assert.IsNotNull(store.GetScaledTile("tile.png", 2));
            Assert.AreEqual(before + 400 * 400 * 4, store.Bytes);

            Assert.IsNotNull(store.GetScaledTile("tile.png", 1));
            Assert.AreEqual(before + 200 * 200 * 4, store.Bytes, "one copy at a time");

            store.Budget = 0;
            store.Trim();
            store.Trim();

            Assert.AreEqual(0, store.Bytes);
        }

        [TestMethod]
        public void AVeryLargePictureIsNotCopied()
        {
            var store = new ImageStore { Source = new OneImage { Bytes = Halves(1500, 1200, SKColors.Red, SKColors.Blue) } };

            Assert.IsNotNull(store.GetScaledTile("tile.png", 1));
            Assert.IsNull(store.GetScaledTile("tile.png", 2), "28 MB for a background is the shader's work");
        }
    }
}
