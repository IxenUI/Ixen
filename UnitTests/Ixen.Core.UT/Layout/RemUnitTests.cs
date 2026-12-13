using Ixen.Core.Language.Xns;
using Ixen.Core.UT.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Core.Visual.Styles.Parsers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Core.UT.Layout
{
    [TestClass]
    public class RemUnitTests
    {
        private VisualElement _root;
        private VisualElement _box;
        private VisualElement _first;
        private VisualElement _second;
        private IxenSurface _surface;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _box = new VisualElement { Name = "generated_rems" };

            _first = new VisualElement { Name = "first" };
            _first.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };

            _second = new VisualElement { Name = "second" };
            _second.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };

            _box.AddChildren(_first, _second);
            _root.AddChild(_box);

            var registry = new StyleRegistry();
            registry.Add(new Ixen.StyleSheets.AllGeneratedStyles_StyleSheet());

            _surface = new IxenSurface(_root) { Styles = registry };
        }

        private void Layout() => _surface.ComputeLayout(800, 800);

        [TestMethod]
        public void ARemIsTheBaseTextSize()
        {
            Layout();

            Assert.AreEqual(140f, _box.ActualWidth, 0.01f, "width: 10rem");
            Assert.AreEqual(35f, _box.ActualHeight, 0.01f, "height: 2.5rem");
            Assert.AreEqual(7f, _box.PaddingTop, 0.01f);
            Assert.AreEqual(14f, _box.PaddingRight, 0.01f);
            Assert.AreEqual(3.5f, _box.PaddingBottom, 0.01f);
            Assert.AreEqual(2f, _box.PaddingLeft, 0.01f, "a px side beside rem sides stays in px");
            Assert.AreEqual(14f, _box.MarginTop, 0.01f);
            Assert.AreEqual(8f, _box.MarginLeft, 0.01f);
        }

        [TestMethod]
        public void RemsGrowWithTheUsersTextSize()
        {
            _surface.FontScale = 2;
            Layout();

            Assert.AreEqual(280f, _box.ActualWidth, 0.01f);
            Assert.AreEqual(70f, _box.ActualHeight, 0.01f);
            Assert.AreEqual(14f, _box.PaddingTop, 0.01f);
            Assert.AreEqual(2f, _box.PaddingLeft, 0.01f, "pixels do not follow the text size");
            Assert.AreEqual(28f, _box.MarginTop, 0.01f);
            Assert.AreEqual(8f, _box.MarginLeft, 0.01f);
        }

        [TestMethod]
        public void AGapInRemsFollowsToo()
        {
            Layout();

            Assert.AreEqual(10f + 14f, _second.Y - _first.Y, 0.01f);

            _surface.FontScale = 1.5f;
            Layout();

            Assert.AreEqual(10f + 21f, _second.Y - _first.Y, 0.01f, "arranged where the measure made room for it");
        }

        [TestMethod]
        public void AFontSizeInRemsIsScaledOnceLikeAnyOther()
        {
            Layout();

            Assert.AreEqual(17.5f, FontSpec.From(_box.StylesHandlers).Size, 0.01f);
            Assert.AreEqual(35f, FontSpec.From(_box.StylesHandlers, 2).Size, 0.01f);
        }

        [TestMethod]
        public void BoundsInRemsFollowTheTextSize()
        {
            _first.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 10 };
            _first.Styles.MinWidth = new MinWidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 56, Rems = true };
            Layout();

            Assert.AreEqual(56f, _first.ActualWidth, 0.01f);

            _surface.FontScale = 2;
            Layout();

            Assert.AreEqual(112f, _first.ActualWidth, 0.01f);
        }

        private VisualElement Animated(string xns, out FakeScheduler scheduler)
        {
            var source = new XnsSource(xns);
            ClassesSet set = source.Compile();

            Assert.IsFalse(source.HasErrors, string.Join(" | ", source.Diagnostics.Select(d => d.Message)));

            var registry = new StyleRegistry();
            registry.Add(set);

            scheduler = new FakeScheduler();

            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            var box = new VisualElement { Name = "box" };
            root.AddChild(box);

            _surface = new IxenSurface(root)
            {
                Styles = registry,
                Scheduler = scheduler,
                FontScale = 2
            };

            Layout();

            return box;
        }

        [TestMethod]
        public void ATransitionBetweenRemsKeepsFollowingTheTextSize()
        {
            VisualElement box = Animated("box {\r\n"
                + "    height: 20px\r\n"
                + "    width: 2rem\r\n"
                + "    transition: width 64ms\r\n"
                + "}\r\n"
                + "wide {\r\n"
                + "    height: 20px\r\n"
                + "    width: 4rem\r\n"
                + "    transition: width 64ms\r\n"
                + "}", out FakeScheduler scheduler);

            Assert.AreEqual(56f, box.ActualWidth, 0.01f);

            box.Name = "wide";
            box.Invalidate();
            Layout();
            scheduler.FireAll();
            Layout();

            Assert.IsTrue(box.ActualWidth > 56f && box.ActualWidth < 112f,
                $"between the two ends at twice the text size; got {box.ActualWidth}");
        }

        [TestMethod]
        public void AKeyframeTrackInRemsFollowsTheTextSize()
        {
            VisualElement box = Animated("@keyframes grow {\r\n"
                + "    0% { width: 1rem }\r\n"
                + "    100% { width: 3rem }\r\n"
                + "}\r\n"
                + "box {\r\n"
                + "    height: 20px\r\n"
                + "    width: 120px\r\n"
                + "    animation: grow 640ms\r\n"
                + "}", out FakeScheduler scheduler);

            scheduler.FireAll();
            Layout();

            Assert.IsTrue(box.ActualWidth >= 28f && box.ActualWidth < 84f,
                $"near the start of a track of 28 to 84 units; got {box.ActualWidth}");
        }

        [TestMethod]
        public void TheParserReadsRemsWhereALengthIsExpected()
        {
            var size = new SizeStyleParser("1.5rem");

            Assert.IsTrue(size.IsValid);
            Assert.AreEqual(SizeUnit.Pixels, size.Descriptor.Unit, "a rem is an absolute length for everything that asks");
            Assert.AreEqual(21f, size.Descriptor.Value, 0.01f);
            Assert.IsTrue(size.Descriptor.Rems);

            Assert.IsTrue(new GapStyleParser("1rem").Descriptor.RowRems);
            Assert.IsTrue(new FontSizeStyleParser("2rem").IsValid);
        }

        [TestMethod]
        public void RemsAreRefusedWhereTheyAreNotFollowed()
        {
            Assert.IsFalse(new RowTemplateStyleParser("1rem 1*").IsValid, "grid tracks");
            Assert.IsFalse(new RowTemplateStyleParser("minmax(2rem, 1*)").IsValid);
            Assert.IsFalse(new SizeStyleParser("calc(10% + 1rem)").IsValid, "calc folds to a % and a px");
            Assert.IsFalse(new SizeStyleParser("1rem+2px").IsValid);
        }
    }
}
