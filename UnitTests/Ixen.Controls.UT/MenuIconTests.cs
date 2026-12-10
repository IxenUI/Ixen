using Ixen.Core;
using Ixen.Core.Accessibility;
using Ixen.Core.Components;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.StyleSheets;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class MenuIconTests
    {
        private const int VIEWPORT = 400;

        private Menu _menu;
        private MenuItem _iconed;
        private MenuItem _plain;
        private IxenSurface _surface;

        [TestInitialize]
        public void Setup()
        {
            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _menu = new Menu { Name = "menu" };
            _iconed = new MenuItem { Name = "save", Text = "Save", IconText = "S" };
            _plain = new MenuItem { Name = "close", Text = "Close" };

            _menu.AddChildren(_iconed, _plain);
            root.AddChild(_menu);

            var registry = new StyleRegistry();
            registry.AddDefaults(new DefaultTheme_StyleSheet());

            _surface = new IxenSurface(root) { Styles = registry };
            _menu.Open = true;

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(VIEWPORT, VIEWPORT);

        [TestMethod]
        public void AGlyphIconSitsInAColumnBeforeTheLabel()
        {
            VisualElement icon = _iconed.IconElement;

            Assert.IsNotNull(icon);
            Assert.AreEqual("S", icon.Text);
            Assert.IsTrue(_iconed.HasState(MenuItem.HAS_ICON));
            Assert.IsFalse(_iconed.ChildElements.Contains(icon), "chrome, so the label stays first");

            Assert.AreEqual(_iconed.X, icon.X, 0.01f);
            Assert.AreEqual(_iconed.ActualHeight, icon.ActualHeight, 0.01f);
            Assert.IsTrue(_iconed.ContentX >= icon.X + icon.ActualWidth - 0.01f,
                "the label starts after the icon column");
            Assert.IsTrue(_iconed.ContentX > _plain.ContentX, "an item without an icon keeps its padding");
        }

        [TestMethod]
        public void ClickingTheIconActivatesTheItem()
        {
            int invoked = 0;
            _iconed.Invoked += (sender, args) => invoked++;

            VisualElement icon = _iconed.IconElement;
            float x = icon.X + icon.ActualWidth / 2;
            float y = icon.Y + icon.ActualHeight / 2;

            _surface.PointerDown(x, y, PointerButton.Left);
            _surface.PointerUp(x, y, PointerButton.Left);

            Assert.AreEqual(1, invoked);
        }

        [TestMethod]
        public void TheCommandsPictureIsTheIconWhenTheItemNamesNone()
        {
            _plain.Command = new Command(() => { }) { Icon = "close.png" };
            Layout();

            Image image = null;

            foreach (VisualElement child in _plain.IconElement.ChildElements)
            {
                image = child as Image ?? image;
            }

            Assert.IsNotNull(image);
            Assert.AreEqual("close.png", image.Source);
            Assert.IsTrue(_plain.HasState(MenuItem.HAS_ICON));
        }

        [TestMethod]
        public void ClearingTheIconRemovesItsColumn()
        {
            float withIcon = _iconed.ContentX;

            _iconed.IconText = null;
            Layout();

            Assert.IsNull(_iconed.IconElement);
            Assert.IsFalse(_iconed.HasState(MenuItem.HAS_ICON));
            Assert.IsTrue(_iconed.ContentX < withIcon);
        }

        [TestMethod]
        public void TheIconIsNotReadOut()
        {
            AccessibleNode item = Find(_surface.BuildAccessibilityTree(), "Save");

            Assert.IsNotNull(item);
            Assert.AreEqual(0, item.Children.Count);
        }

        private static AccessibleNode Find(AccessibleNode node, string name)
        {
            if (node.Name == name)
            {
                return node;
            }

            foreach (AccessibleNode child in node.Children)
            {
                AccessibleNode found = Find(child, name);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
