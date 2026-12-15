using Ixen.Core.Language.Xnl;
using Ixen.Core.Language.Xns;
using Ixen.Core.Visual.Classes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlLocationsTests
    {
        [TestMethod]
        public void AnIdentifierInARegionHeaderIsABindingWithItsScopes()
        {
            string view = "list {} [\n\t@var limit = Count + 1;\n\t@foreach (var item in Albums) key (item.Id) {\n\t\trow {}\n\t@}\n\t@if (Shown && limit > 0) {\n\t\tbox {}\n\t@}\n]";

            XnlLocation source = XnlLocations.At(view, view.IndexOf("Albums") + 2);
            XnlLocation key = XnlLocations.At(view, view.IndexOf("item.Id") + 6);
            XnlLocation condition = XnlLocations.At(view, view.IndexOf("Shown") + 5);
            XnlLocation initializer = XnlLocations.At(view, view.IndexOf("Count"));
            XnlLocation declaration = XnlLocations.At(view, view.IndexOf("var item") + 5);

            Assert.AreEqual(XnlLocationKind.Binding, source.Kind);
            Assert.AreEqual("Albums", source.Name);
            Assert.AreEqual(" Albums", source.Binding.Expression);
            Assert.AreEqual(1, source.Binding.Scopes.Count);
            Assert.AreEqual("Id", key.Name);
            Assert.AreEqual("item.Id", key.Binding.Expression);
            Assert.AreEqual("foreach (var item in Albums) {", key.Binding.Scopes.Last());
            Assert.AreEqual("Shown", condition.Name);
            Assert.AreEqual("Shown", condition.Binding.Expression);
            Assert.AreEqual("Count", initializer.Name);
            Assert.AreEqual(XnlLocationKind.None, declaration.Kind);
        }

        private static XnlLocation At(string content)
        {
            int caret = content.IndexOf('|');

            return XnlLocations.At(content.Remove(caret, 1), caret);
        }

        [TestMethod]
        public void TheClassNamesAreTheClassRulesOnly()
        {
            ClassesSet classes = new XnsSource(
                ".card { width: 10px }\n.card:hover { width: 12px }\n.wide, .tall { width: 1* }\n#Button { width: 2px }\nrow { width: 3px }\n@keyframes pulse { from { opacity: 0 } to { opacity: 1 } }")
                .Compile();

            CollectionAssert.AreEquivalent(new[] { "card", "wide", "tall" }, XnlLocations.ClassNames(classes).ToArray());
        }

        [TestMethod]
        public void TheWordBeingTypedInAClassValueIsAClassValue()
        {
            string content = "card { class: \"big sm\" }";
            XnlCompletionContext located = XnlCompletions.Locate(content, content.IndexOf("sm") + 2);

            Assert.AreEqual(XnlCompletionKind.PropertyValue, located.Kind);
            Assert.AreEqual("class", located.PropertyName);
            Assert.AreEqual(content.IndexOf("sm"), located.SpanStart);
            Assert.AreEqual(2, located.SpanLength);
        }

        [TestMethod]
        public void TheElementTypeAndNameAreFound()
        {
            XnlLocation type = At("tip<Tool|tip> {}");

            Assert.AreEqual(XnlLocationKind.ElementType, type.Kind);
            Assert.AreEqual("Tooltip", type.Name);

            XnlLocation name = At("ti|p<Tooltip> {}");

            Assert.AreEqual(XnlLocationKind.ElementName, name.Kind);
            Assert.AreEqual("tip", name.Name);
        }

        [TestMethod]
        public void APropertyKnowsTheTypeOfItsElement()
        {
            XnlLocation property = At("tip<Tooltip> { cap|tion: \"Play\" }");

            Assert.AreEqual(XnlLocationKind.PropertyName, property.Kind);
            Assert.AreEqual("caption", property.Name);
            Assert.AreEqual("Tooltip", property.TypeName);
        }

        [TestMethod]
        public void AnIdentifierInABindingCarriesTheWholeWordAndItsScopes()
        {
            XnlLocation location = At(
                "list {} [\n\t@foreach (var album in Albums) {\n\t\trow { text: {album.Ti|tle.Length} }\n\t@}\n]");

            Assert.AreEqual(XnlLocationKind.Binding, location.Kind);
            Assert.AreEqual("Title", location.Name);
            Assert.AreEqual("album.Title", location.Binding.Expression);
            Assert.AreEqual(5, location.Binding.SpanLength);
            CollectionAssert.AreEqual(new[] { "foreach (var album in Albums) {" }, location.Binding.Scopes.ToArray());
        }

        [TestMethod]
        public void TheEndOfAWordStillCounts()
        {
            Assert.AreEqual("Play", At("row { click: {Play|()} }").Name);
            Assert.AreEqual("Tooltip", At("tip<Tooltip|> {}").Name);
        }

        [TestMethod]
        public void NothingInsideAStringOfABinding()
        {
            Assert.AreEqual(XnlLocationKind.None, At("row { text: {T(\"sta|tus\")} }").Kind);
        }

        [TestMethod]
        public void ALoopVariableIsDeclaredByTheNearestRegionAbove()
        {
            string content = "a {} [\n\t@foreach (var album in Old) {\n\t@}\n\t@foreach (var album in Albums) key (album.Id) {\n\t\trow { text: {album.Title} }\n\t@}\n]";
            int use = content.IndexOf("{album.Title", System.StringComparison.Ordinal) + 1;

            Assert.AreEqual(content.IndexOf("album in Albums", System.StringComparison.Ordinal),
                XnlLocations.DeclarationOf(content, "album", use));
        }

        [TestMethod]
        public void ForCountersAndLocalDeclarationsAreFoundToo()
        {
            string content = "@var total = 3;\na {} [\n\t@for (int i = 0; i < total; i++) {\n\t\trow { text: {i + total} }\n\t@}\n]";
            int use = content.IndexOf("{i + total", System.StringComparison.Ordinal) + 1;

            Assert.AreEqual(content.IndexOf("i = 0", System.StringComparison.Ordinal), XnlLocations.DeclarationOf(content, "i", use));
            Assert.AreEqual(content.IndexOf("total =", System.StringComparison.Ordinal), XnlLocations.DeclarationOf(content, "total", use));
            Assert.AreEqual(-1, XnlLocations.DeclarationOf(content, "tot", use));
        }

        [TestMethod]
        public void AClassNameFindsItsRules()
        {
            XnlLocation location = At("row { class: \"wide is-sel|ected\" }");

            Assert.AreEqual(XnlLocationKind.ClassName, location.Kind);
            Assert.AreEqual("is-selected", location.Name);

            ClassesSet classes = new XnsSource(".wide { width: 10px }\n.is-selected { width: 20px }\n.is-selected:hover { width: 30px }").Compile();

            Assert.AreEqual(2, XnlLocations.Rules(classes, location).Count);
        }

        [TestMethod]
        public void AnElementNameFindsItsRuleButNotAClassOfTheSameName()
        {
            ClassesSet classes = new XnsSource("row { width: 10px }\n.row { width: 20px }\n#row { width: 30px }").Compile();

            Assert.AreEqual(1, XnlLocations.Rules(classes, At("ro|w {}")).Count);
        }
    }
}
