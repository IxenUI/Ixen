using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class SplitterAutoCollapseTests
    {
        private const float BAR = 8;
        private const float THRESHOLD = 500;

        private VisualElement _root;
        private VisualElement _pane;
        private VisualElement _rest;
        private Splitter _splitter;
        private IxenSurface _surface;
        private int _collapsedChanges;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            var body = new VisualElement { Name = "body" };
            body.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };
            body.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 200 };

            _pane = new VisualElement { Name = "pane", Focusable = true };
            _rest = new VisualElement { Name = "rest" };
            _rest.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };

            _splitter = new Splitter { Name = "splitter", Size = 180, CollapseBelow = THRESHOLD };
            _splitter.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = BAR };
            _splitter.CollapsedChanged += (sender, e) => _collapsedChanges++;

            body.AddChildren(_pane, _splitter, _rest);
            _root.AddChild(body);

            _surface = new IxenSurface(_root) { Styles = new StyleRegistry() };
        }

        private void Layout(int width) => _surface.ComputeLayout(width, 300);

        [TestMethod]
        public void WideEnoughThePaneKeepsItsSize()
        {
            Layout(800);

            Assert.IsFalse(_splitter.IsFolded);
            Assert.AreEqual(180, _pane.ActualWidth, 0.5f);
        }

        [TestMethod]
        public void NarrowerThanTheThresholdItFoldsInTheSameFrame()
        {
            Layout(800);
            Layout(400);

            Assert.IsTrue(_splitter.IsAutoCollapsed);
            Assert.AreEqual(0, _pane.ActualWidth, 0.5f, "the frame that crossed the threshold already shows it folded");
            Assert.AreEqual(400 - BAR, _rest.ActualWidth, 0.5f);
            Assert.IsTrue(_splitter.HasState(Splitter.COLLAPSED));
            Assert.IsFalse(_splitter.Collapsed, "the user's own choice is not touched");
            Assert.AreEqual(0, _collapsedChanges, "and nothing is written back to a binding");
        }

        [TestMethod]
        public void AWindowThatOpensNarrowStartsFolded()
        {
            Layout(400);

            Assert.IsTrue(_splitter.IsAutoCollapsed);
            Assert.AreEqual(0, _pane.ActualWidth, 0.5f);
        }

        [TestMethod]
        public void WideAgainItComesBackAtItsSize()
        {
            Layout(800);
            Layout(400);
            Layout(800);

            Assert.IsFalse(_splitter.IsFolded);
            Assert.AreEqual(180, _pane.ActualWidth, 0.5f);
            Assert.IsFalse(_splitter.HasState(Splitter.COLLAPSED));
        }

        [TestMethod]
        public void AFoldedPaneLetsGoOfTheFocus()
        {
            Layout(800);
            _surface.Focus(_pane);

            Layout(400);
            Layout(400);

            Assert.AreNotEqual(_pane, _surface.FocusedElement, "a pane folded away cannot hold the focus");
        }

        [TestMethod]
        public void EnterOpensItWhileNarrowAndAgainFoldsIt()
        {
            Layout(400);
            _surface.Focus(_splitter);

            _surface.KeyDown(Key.Enter, KeyModifiers.None);
            Layout(400);

            Assert.IsFalse(_splitter.IsFolded, "the user can ask for the pane while the window is narrow");
            Assert.AreEqual(180, _pane.ActualWidth, 0.5f);

            Layout(420);

            Assert.IsFalse(_splitter.IsFolded, "and it stays open while the window stays narrow");

            _surface.KeyDown(Key.Enter, KeyModifiers.None);
            Layout(420);

            Assert.IsTrue(_splitter.IsAutoCollapsed);
        }

        [TestMethod]
        public void HeldOpenUntilTheWindowIsWideAgain()
        {
            Layout(400);
            _surface.Focus(_splitter);
            _surface.KeyDown(Key.Enter, KeyModifiers.None);
            Layout(400);

            Layout(800);
            Layout(400);

            Assert.IsTrue(_splitter.IsAutoCollapsed, "once wide, narrowing again folds it again");
        }

        [TestMethod]
        public void TurningItOffOpensThePane()
        {
            Layout(400);

            _splitter.CollapseBelow = 0;
            Layout(400);

            Assert.IsFalse(_splitter.IsFolded);
            Assert.AreEqual(180, _pane.ActualWidth, 0.5f);
        }
    }
}
