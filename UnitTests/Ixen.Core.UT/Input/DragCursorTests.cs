using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Core.UT.Input
{
    [TestClass]
    public class DragCursorTests
    {
        private const int VIEWPORT = 300;
        private const float X = 20;
        private const float SOURCE = 25;
        private const float TARGET = 75;
        private const float PLAIN = 125;

        private VisualElement _source;
        private VisualElement _target;
        private IxenSurface _surface;
        private object _payload;
        private bool _welcome;

        private static VisualElement Box(string name)
        {
            var element = new VisualElement { Name = name };
            element.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100 };
            element.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 50 };
            return element;
        }

        [TestInitialize]
        public void Setup()
        {
            _payload = "song";
            _welcome = true;

            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _source = Box("source");
            _source.Styles.Cursor = new CursorStyleDescriptor { Value = CursorKind.Hand };
            _source.PointerDragStart += (sender, e) =>
            {
                e.Handled = true;
                e.Data = _payload;
            };

            _target = Box("target");
            _target.AllowDrop = true;
            _target.DragEnter += (sender, e) => e.Accepted = _welcome;
            _target.DragOver += (sender, e) => e.Accepted = _welcome;

            root.AddChildren(_source, _target, Box("plain"));

            _surface = new IxenSurface(root) { Styles = new StyleRegistry() };
            _surface.ComputeLayout(VIEWPORT, VIEWPORT);
        }

        private void Lift()
        {
            _surface.PointerMove(X, SOURCE);
            _surface.PointerDown(X, SOURCE, PointerButton.Left);
            _surface.PointerMove(X, SOURCE + 8);
        }

        [TestMethod]
        public void SomethingCarriedOverAPlaceThatTakesItShowsTheDropCursor()
        {
            Lift();
            _surface.PointerMove(X, TARGET);

            Assert.AreEqual(CursorKind.Drop, _surface.Cursor);
        }

        [TestMethod]
        public void SomethingCarriedWhereNothingTakesItShowsNoDrop()
        {
            Lift();

            Assert.AreEqual(CursorKind.NoDrop, _surface.Cursor, "not even over where it came from");

            _surface.PointerMove(X, PLAIN);

            Assert.AreEqual(CursorKind.NoDrop, _surface.Cursor);

            _welcome = false;
            _surface.PointerMove(X, TARGET);

            Assert.AreEqual(CursorKind.NoDrop, _surface.Cursor, "a target that refuses it");
        }

        [TestMethod]
        public void LettingGoGivesTheElementsCursorBack()
        {
            Lift();
            _surface.PointerMove(X, TARGET);
            _surface.PointerMove(X, SOURCE);
            _surface.PointerUp(X, SOURCE, PointerButton.Left);

            Assert.AreEqual(CursorKind.Hand, _surface.Cursor);
        }

        [TestMethod]
        public void ADragThatCarriesNothingKeepsItsCursor()
        {
            _payload = null;

            Lift();
            _surface.PointerMove(X, TARGET);

            Assert.AreEqual(CursorKind.Hand, _surface.Cursor, "a slider thumb or a splitter is not a drop");
        }
    }
}
