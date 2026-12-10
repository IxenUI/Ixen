using Ixen.Core.Rendering;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;

namespace Ixen.Core.UT.Text
{
    [TestClass]
    public class ScaledTextMetricsTests
    {
        private const string TEXT = "The prioritized audio format when downloading the content";
        private const float SIZE = 13;

        private static VisualElement Label()
        {
            var label = new VisualElement { Name = "label", Text = TEXT };
            label.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            label.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };
            label.Styles.FontSize = new FontSizeStyleDescriptor { Value = SIZE };
            label.Styles.TextWrap = new TextWrapStyleDescriptor { Value = TextWrap.NoWrap };
            return label;
        }

        private static IxenSurface Surface(VisualElement label, float scale)
        {
            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            root.AddChild(label);

            var surface = new IxenSurface(root)
            {
                Styles = new StyleRegistry(),
                Scale = scale
            };

            surface.ComputeLayout((int)(2000 * scale), (int)(400 * scale));

            return surface;
        }

        private static float Width(bool linear)
        {
            SKTypeface face = FontCache.Get(new FontSpec(null, SIZE, false, false)).Typeface;

            using (var font = new SKFont(face, SIZE) { LinearMetrics = linear, Subpixel = linear })
            {
                return font.MeasureText(TEXT);
            }
        }

        private static void RequireHintedAdvances()
        {
            if (System.Math.Abs(Width(true) - Width(false)) < 0.01f)
            {
                Assert.Inconclusive("this machine's default face gives the same advances hinted or not");
            }
        }

        [TestMethod]
        public void AtScaleOneTextIsMeasuredWithHintedAdvances()
        {
            RequireHintedAdvances();

            VisualElement label = Label();
            Surface(label, 1);

            Assert.AreEqual(Width(false), label.TextLayout.Width, 0.01f);
        }

        [TestMethod]
        public void AtAnotherScaleTextIsMeasuredWithLinearAdvances()
        {
            RequireHintedAdvances();

            VisualElement label = Label();
            Surface(label, 2.625f);

            Assert.AreEqual(Width(true), label.TextLayout.Width, 0.01f,
                "advances hinted at the logical size are multiplied by the scale when drawn");
        }

        [TestMethod]
        public void LeavingScaleOneMeasuresTheTextAgain()
        {
            RequireHintedAdvances();

            VisualElement label = Label();
            IxenSurface surface = Surface(label, 1);

            surface.Scale = 2.625f;
            surface.ComputeLayout(5250, 1050);

            Assert.AreEqual(Width(true), label.TextLayout.Width, 0.01f);
        }
    }
}
