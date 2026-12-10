using Ixen.Core;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class VirtualListShrinkTests
    {
        private VirtualList _list;
        private IxenSurface _surface;

        private void Show(List<string> items)
        {
            _list.SetItems(items, () => new VisualElement { Name = "row" },
                (row, index) => row.Text = items[index]);
            _surface.ComputeLayout(300, 300);
        }

        [TestInitialize]
        public void Setup()
        {
            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _list = new VirtualList { Name = "list", ItemHeight = 20 };
            _list.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 200 };
            _list.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100 };
            root.AddChild(_list);

            _surface = new IxenSurface(root) { Styles = new StyleRegistry() };
            Show(new List<string> { "a", "b", "c" });
        }

        [TestMethod]
        public void RowsLeftOverWhenTheListShrinksAreHidden()
        {
            Show(new List<string> { "only" });

            Assert.AreEqual("only", _list.ChildElements[1].Text);
            Assert.IsFalse(_list.ChildElements[1].IsHiddenInTree);
            Assert.IsTrue(_list.ChildElements[2].IsHiddenInTree);
            Assert.IsTrue(_list.ChildElements[3].IsHiddenInTree);
        }

        [TestMethod]
        public void AHiddenRowComesBackWhenTheListGrowsAgain()
        {
            Show(new List<string> { "only" });
            Show(new List<string> { "x", "y", "z" });

            Assert.AreEqual("y", _list.ChildElements[2].Text);
            Assert.IsFalse(_list.ChildElements[2].IsHiddenInTree);
            Assert.IsFalse(_list.ChildElements[3].IsHiddenInTree);
        }
    }
}
