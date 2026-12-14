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
    }
}
