using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlUsagesTests
    {
        private static XnlLocation Selector(string sheet)
        {
            int caret = sheet.IndexOf('|');

            return XnlUsages.SelectorAt(sheet.Remove(caret, 1), caret);
        }

        [TestMethod]
        public void TheWordUnderTheCaretSaysWhatTheSelectorTargets()
        {
            XnlLocation type = Selector("#Butt|on:hover { width: 1px }");
            XnlLocation name = Selector("card {\n\t> ti|tle { width: 1px }\n}");
            XnlLocation css = Selector(".wide, .t|all { width: 1px }");

            Assert.AreEqual(XnlLocationKind.ElementType, type.Kind);
            Assert.AreEqual("Button", type.Name);
            Assert.AreEqual(XnlLocationKind.ElementName, name.Kind);
            Assert.AreEqual("title", name.Name);
            Assert.AreEqual(XnlLocationKind.ClassName, css.Kind);
            Assert.AreEqual("tall", css.Name);
            Assert.AreEqual(XnlLocationKind.None, Selector(".card:ho|ver { width: 1px }").Kind);
            Assert.AreEqual(XnlLocationKind.None, Selector(".card { wid|th: 1px }").Kind);
        }

        [TestMethod]
        public void EachKindIsFoundWhereTheViewUsesIt()
        {
            string view = "card<Button> { class: \"tall big\" } [\n\ttitle<Text> { class: {Extra} text: \"tall\" }\n\tother { class: \"big tall-ish {Pick(\"tall\")} tall\" }\n]";

            var classes = XnlUsages.In(view, new XnlLocation(XnlLocationKind.ClassName, "tall", null, 0, 0, null));
            var types = XnlUsages.In(view, new XnlLocation(XnlLocationKind.ElementType, "Button", null, 0, 0, null));
            var names = XnlUsages.In(view, new XnlLocation(XnlLocationKind.ElementName, "title", null, 0, 0, null));

            Assert.AreEqual(2, classes.Count);
            Assert.IsTrue(classes.All(c => view.Substring(c.SpanStart, c.SpanLength) == "tall"));
            Assert.AreEqual(view.IndexOf("tall big"), classes[0].SpanStart);
            Assert.AreEqual(view.LastIndexOf("tall\""), classes[1].SpanStart);
            Assert.AreEqual(view.IndexOf("Button"), types.Single().SpanStart);
            Assert.AreEqual(view.IndexOf("title"), names.Single().SpanStart);
        }

        [TestMethod]
        public void ACaptionNamesItsTargetByElementName()
        {
            string view = "box {} [\n\tcaption { label-for: \"title\" text: \"title\" }\n\ttitle<TextField> {}\n]";

            var names = XnlUsages.In(view, new XnlLocation(XnlLocationKind.ElementName, "title", null, 0, 0, null));

            CollectionAssert.AreEqual(
                new[] { view.IndexOf("title\""), view.LastIndexOf("title<") },
                names.Select(n => n.SpanStart).ToArray());
        }

        [TestMethod]
        public void ASheetUsesASelectorInEveryRuleThatNamesIt()
        {
            string sheet = ".tall { width: 1px }\ncard:hover {\n\t> .tall:not(.wide) { height: 2px }\n\ttitle { anchor: card }\n}\n.tall-ish, #tall, row:nth-child(2n) { width: 3px }";

            var classes = XnlUsages.InSheet(sheet, new XnlLocation(XnlLocationKind.ClassName, "tall", null, 0, 0, null));
            var cards = XnlUsages.InSheet(sheet, new XnlLocation(XnlLocationKind.ElementName, "card", null, 0, 0, null));
            var types = XnlUsages.InSheet(sheet, new XnlLocation(XnlLocationKind.ElementType, "tall", null, 0, 0, null));
            var n = XnlUsages.InSheet(sheet, new XnlLocation(XnlLocationKind.ElementName, "n", null, 0, 0, null));

            CollectionAssert.AreEqual(new[] { 1, sheet.IndexOf(".tall:not") + 1 }, classes.Select(c => c.SpanStart).ToArray());
            CollectionAssert.AreEqual(new[] { sheet.IndexOf("card:"), sheet.IndexOf("card }") }, cards.Select(c => c.SpanStart).ToArray());
            Assert.AreEqual(sheet.IndexOf("#tall") + 1, types.Single().SpanStart);
            Assert.AreEqual(0, n.Count);
        }
    }
}
