using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlBindingCompletionTests
    {
        private static XnlCompletionContext Locate(string content)
        {
            int caret = content.IndexOf('|');

            return XnlCompletions.Locate(content.Remove(caret, 1), caret);
        }

        private static string Typed(string content)
        {
            int caret = content.IndexOf('|');
            XnlCompletionContext context = Locate(content);

            return content.Remove(caret, 1).Substring(context.SpanStart, context.SpanLength);
        }

        [TestMethod]
        public void ABareBindingIsLocatedWithItsPropertyAndTheWordBeingTyped()
        {
            XnlCompletionContext context = Locate("title<Text> { text: {Na| }");

            Assert.AreEqual(XnlCompletionKind.Binding, context.Kind);
            Assert.AreEqual("Text", context.TypeName);
            Assert.AreEqual("text", context.PropertyName);
            Assert.AreEqual("Na", context.Expression);
            Assert.IsFalse(context.TwoWay);
            Assert.AreEqual("Na", Typed("title<Text> { text: {Na| }"));
        }

        [TestMethod]
        public void ABindingInsideAQuotedValueKeepsTheExpressionUpToTheCaret()
        {
            XnlCompletionContext context = Locate("title { text: \"Hello {user.Na|\" }");

            Assert.AreEqual(XnlCompletionKind.Binding, context.Kind);
            Assert.AreEqual("text", context.PropertyName);
            Assert.AreEqual("user.Na", context.Expression);
            Assert.AreEqual("Na", Typed("title { text: \"Hello {user.Na|\" }"));
        }

        [TestMethod]
        public void AnEarlierClosedBindingInTheSameValueDoesNotHideTheProperty()
        {
            XnlCompletionContext context = Locate("title { text: \"{First} and {Sec|\" }");

            Assert.AreEqual("text", context.PropertyName);
            Assert.AreEqual("Sec", context.Expression);
        }

        [TestMethod]
        public void AnEarlierQuotedValueDoesNotLendItsPropertyToABareBinding()
        {
            XnlCompletionContext context = Locate("save { shortcut: \"Ctrl+S\" }\nrow { click: {Play(|) }");

            Assert.AreEqual("click", context.PropertyName);
        }

        [TestMethod]
        public void TwoWayBindingsAreLocatedBareAndQuoted()
        {
            Assert.IsTrue(Locate("field<TextField> { text: [Na| }").TwoWay);

            XnlCompletionContext quoted = Locate("field<TextField> { text: \"[Na|\" }");

            Assert.AreEqual(XnlCompletionKind.Binding, quoted.Kind);
            Assert.IsTrue(quoted.TwoWay);
            Assert.AreEqual("Na", quoted.Expression);
        }

        [TestMethod]
        public void NothingIsProposedInsideAStringOfTheExpression()
        {
            Assert.AreEqual(XnlCompletionKind.None, Locate("title { text: {T(\"sta| }").Kind);
            Assert.AreEqual(XnlCompletionKind.Binding, Locate("title { text: {T(\"status\") + Su| }").Kind);
        }

        [TestMethod]
        public void TheEnclosingLoopsAreKeptWithoutTheirKey()
        {
            XnlCompletionContext context = Locate(
                "list {} [\n\t@foreach (var album in Albums) key (album.Id) {\n\t\trow { text: {album.|} }\n\t@}\n]");

            CollectionAssert.AreEqual(new[] { "foreach (var album in Albums) {" }, context.Scopes.ToArray());
        }

        [TestMethod]
        public void AClosedRegionLeavesNothingBehindButADeclarationAboveStays()
        {
            XnlCompletionContext context = Locate(
                "@var total = Albums.Count;\nlist {} [\n\t@for (int i = 0; i < 3; i++) {\n\t\t@var twice = i * 2;\n\t\trow {}\n\t@}\n\tlast { text: {to|} }\n]");

            CollectionAssert.AreEqual(new[] { "var total = Albums.Count;" }, context.Scopes.ToArray());
        }

        [TestMethod]
        public void NestedRegionsAndAnElseAreKeptInOrder()
        {
            XnlCompletionContext context = Locate(
                "list {} [\n\t@for (int i = 0; i < 3; i++) {\n\t\t@var twice = i * 2;\n\t\t@if (twice > 2) {\n\t\t\tbig {}\n\t\t@} else {\n\t\t\tsmall { text: {tw|} }\n\t\t@}\n\t@}\n]");

            CollectionAssert.AreEqual(
                new[] { "for (int i = 0; i < 3; i++) {", "var twice = i * 2;", "{" },
                context.Scopes.ToArray());
        }

        [TestMethod]
        public void QualifyingPrefixesOnlyTheNamesItIsGivenAndNeverAfterADot()
        {
            string qualified = XnlExpressions.Qualify("Name.Length + Count(\"Name\") + x.Name",
                id => id == "Name" || id == "Count" ? "model" : null);

            Assert.AreEqual("model.Name.Length + model.Count(\"Name\") + x.Name", qualified);
        }
    }
}
