using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Core.UT.Input
{
    [TestClass]
    public class SpatialNavigationTests
    {
        private const int VIEWPORT = 600;

        private VisualElement _root;
        private IxenSurface _surface;

        private VisualElement Box(string name, float left, float top, float width = 80, float height = 40)
        {
            var element = new VisualElement { Name = name, Focusable = true };
            element.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = left };
            element.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = top };
            element.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = width };
            element.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = height };
            _root.AddChild(element);
            return element;
        }

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Absolute };
            _surface = new IxenSurface(_root) { Styles = new StyleRegistry(), SpatialNavigation = true };
        }

        private void Layout() => _surface.ComputeLayout(VIEWPORT, VIEWPORT);

        private bool Press(Key key)
        {
            bool handled = _surface.KeyDown(key, KeyModifiers.None);
            Layout();
            return handled;
        }

        [TestMethod]
        public void ArrowsMoveToTheNeighbourInThatDirection()
        {
            VisualElement a = Box("a", 0, 0);
            VisualElement b = Box("b", 100, 0);
            VisualElement c = Box("c", 0, 100);
            VisualElement d = Box("d", 100, 100);
            Layout();
            _surface.Focus(a);

            Press(Key.Right);
            Assert.AreEqual(b, _surface.FocusedElement);

            Press(Key.Down);
            Assert.AreEqual(d, _surface.FocusedElement);

            Press(Key.Left);
            Assert.AreEqual(c, _surface.FocusedElement);

            Press(Key.Up);
            Assert.AreEqual(a, _surface.FocusedElement);
        }

        [TestMethod]
        public void SidewaysANeighbourInLineBeatsACloserOneAskew()
        {
            VisualElement from = Box("from", 0, 0, 40, 20);
            VisualElement inLine = Box("inline", 300, 0, 40, 20);
            Box("askew", 50, 40, 40, 20);
            Layout();
            _surface.Focus(from);

            Press(Key.Right);

            Assert.AreEqual(inLine, _surface.FocusedElement,
                "a row of buttons is walked along the row, not down into the next one because it starts nearer");
        }

        [TestMethod]
        public void TheNearestAheadWinsOverAFartherOne()
        {
            VisualElement from = Box("from", 0, 0);
            Box("far", 0, 300);
            VisualElement near = Box("near", 0, 100);
            Layout();
            _surface.Focus(from);

            Press(Key.Down);

            Assert.AreEqual(near, _surface.FocusedElement);
        }

        [TestMethod]
        public void WithNothingAheadTheFocusStays()
        {
            VisualElement a = Box("a", 0, 0);
            Box("b", 100, 0);
            Layout();
            _surface.Focus(a);

            Press(Key.Left);
            Press(Key.Up);

            Assert.AreEqual(a, _surface.FocusedElement);
        }

        [TestMethod]
        public void WithNoFocusAnArrowFocusesTheFirstStop()
        {
            VisualElement a = Box("a", 0, 0);
            Box("b", 100, 0);
            Layout();

            Assert.IsTrue(Press(Key.Down));
            Assert.AreEqual(a, _surface.FocusedElement);
        }

        [TestMethod]
        public void AnElementLeftOutOfTheTabOrderIsStillReachable()
        {
            VisualElement a = Box("a", 0, 0);
            VisualElement b = Box("b", 100, 0);
            b.TabIndex = -1;
            Layout();
            _surface.Focus(a);

            Press(Key.Right);

            Assert.AreEqual(b, _surface.FocusedElement,
                "a roving group keeps one Tab stop, but a remote must still reach each member");
        }

        [TestMethod]
        public void HiddenAndDisabledElementsAreSkipped()
        {
            VisualElement a = Box("a", 0, 0);
            VisualElement hidden = Box("hidden", 100, 0);
            hidden.Styles.Visibility = new VisibilityStyleDescriptor { Value = Visibility.Hidden };
            VisualElement disabled = Box("disabled", 200, 0);
            disabled.Enabled = false;
            VisualElement c = Box("c", 300, 0);
            Layout();
            _surface.Focus(a);

            Press(Key.Right);

            Assert.AreEqual(c, _surface.FocusedElement);
        }

        [TestMethod]
        public void AnElementThatHandlesTheArrowKeepsIt()
        {
            VisualElement a = Box("a", 0, 0);
            Box("b", 100, 0);
            a.KeyDown += (sender, args) => args.Handled = true;
            Layout();
            _surface.Focus(a);

            Press(Key.Right);

            Assert.AreEqual(a, _surface.FocusedElement, "a slider or a list answers its arrows first");
        }

        [TestMethod]
        public void AModalLayerKeepsTheArrowsInside()
        {
            VisualElement page = Box("page", 0, 200);
            var layer = new VisualElement { Name = "layer", Modal = true };
            layer.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Fixed };
            layer.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            layer.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            var inside = new VisualElement { Name = "inside", Focusable = true };
            inside.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 80 };
            inside.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40 };
            layer.AddChild(inside);
            _root.AddChild(layer);
            Layout();
            _surface.Focus(inside);

            Press(Key.Down);

            Assert.AreEqual(inside, _surface.FocusedElement);
            Assert.AreNotEqual(page, _surface.FocusedElement);
        }

        [TestMethod]
        public void OffByDefaultTheArrowsDoNotMoveTheFocus()
        {
            _surface.SpatialNavigation = false;
            VisualElement a = Box("a", 0, 0);
            Box("b", 100, 0);
            Layout();
            _surface.Focus(a);

            Press(Key.Right);

            Assert.AreEqual(a, _surface.FocusedElement, "on a desktop the arrows scroll, as they always did");
        }

        [TestMethod]
        public void AModifiedArrowIsNotANavigation()
        {
            VisualElement a = Box("a", 0, 0);
            Box("b", 100, 0);
            Layout();
            _surface.Focus(a);

            _surface.KeyDown(Key.Right, KeyModifiers.Shift);

            Assert.AreEqual(a, _surface.FocusedElement);
        }
    }
}
