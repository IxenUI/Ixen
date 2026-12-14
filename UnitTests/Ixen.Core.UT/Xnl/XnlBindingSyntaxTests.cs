using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlBindingSyntaxTests
    {
        private static List<XnlToken> ValuesOf(string source)
        {
            var xnlSource = new XnlSource(source);
            List<XnlToken> tokens = xnlSource.Tokenize();

            Assert.IsFalse(xnlSource.HasErrors, source);

            return tokens.Where(t => t.Type == XnlTokenType.PropertyValue).ToList();
        }

        private static string Kinds(string text)
        {
            return string.Join(" ", XnlExpressions.Spans(text, 0, text.Length)
                .Select(s => s.Kind + ":" + text.Substring(s.Index, s.Length)));
        }

        [TestMethod]
        public void ABindingNeedsNoQuotes()
        {
            string source = @"el { text: {Count(State.Items)} }";
            XnlToken value = ValuesOf(source).Single();

            Assert.AreEqual("{Count(State.Items)}", value.Content);
            Assert.AreEqual(source.IndexOf('{', 4), value.Index);
            Assert.AreEqual(value.Content.Length, value.Length);
        }

        [TestMethod]
        public void ABareBindingTakesStringsAndBracesWithoutEscapes()
        {
            List<XnlToken> values = ValuesOf(@"el { caption: {T(""a}b"", '}')} class: {Pick(new[] { 1, 2 })} }");

            Assert.AreEqual(2, values.Count);
            Assert.AreEqual(@"{T(""a}b"", '}')}", values[0].Content);
            Assert.AreEqual("{Pick(new[] { 1, 2 })}", values[1].Content);
        }

        [TestMethod]
        public void ATwoWayBindingNeedsNoQuotesEither()
        {
            List<XnlToken> values = ValuesOf(@"field<TextField> { text: [Name] placeholder: ""Name"" }");

            CollectionAssert.AreEqual(new[] { "[Name]", "Name" }, values.Select(v => v.Content).ToArray());
        }

        [TestMethod]
        public void TheBlockGoesOnAfterABareValue()
        {
            var xnlSource = new XnlSource("el { text: {A} } [\r\n\tchild { text: [B] }\r\n]");
            List<XnlToken> tokens = xnlSource.Tokenize();

            Assert.IsFalse(xnlSource.HasErrors);
            Assert.AreEqual(1, tokens.Count(t => t.Type == XnlTokenType.ChildrenBegin));
            Assert.AreEqual(1, tokens.Count(t => t.Type == XnlTokenType.ChildrenEnd));
            Assert.AreEqual(2, tokens.Count(t => t.Type == XnlTokenType.PropertiesEnd));
        }

        [TestMethod]
        public void AQuoteInsideAnExpressionDoesNotEndAQuotedValue()
        {
            List<XnlToken> values = ValuesOf(@"el { text: ""{T(""status"")}: {Count(Items)}"" class: ""x"" }");

            CollectionAssert.AreEqual(new[] { @"{T(""status"")}: {Count(Items)}", "x" },
                values.Select(v => v.Content).ToArray());
        }

        [TestMethod]
        public void EscapesAreDecodedOnlyOutsideExpressions()
        {
            XnlToken value = ValuesOf(@"el { text: ""a\n{F(""b\n"")}\t"" }").Single();

            Assert.AreEqual("a\n{F(\"b\\n\")}\t", value.Content,
                "the expression is C#: its escapes belong to its own string literal");
        }

        [TestMethod]
        public void DoubledBracesAndLoneBracesStayText()
        {
            Assert.AreEqual("{{x}} \"q\"", ValuesOf(@"el { text: ""{{x}} \""q\"""" }").Single().Content);
            Assert.AreEqual("a { b", ValuesOf(@"el { text: ""a { b"" }").Single().Content);
        }

        [TestMethod]
        public void AnUnclosedBareBindingIsReportedOnItsLine()
        {
            var xnlSource = new XnlSource("el { text: {Count(\r\n}\r\nnext {}");

            xnlSource.Tokenize();

            Assert.IsTrue(xnlSource.HasErrors);
            StringAssert.Contains(xnlSource.Diagnostics.First().Message, "not closed");
        }

        [TestMethod]
        public void TheSpansTellMethodsStringsAndMembersApart()
        {
            Assert.AreEqual(
                @"Delimiter:{ Method:T String:""status.label"" Delimiter:} Text: x  Delimiter:{ Method:Count Identifier:State Identifier:Items Delimiter:}",
                Kinds(@"{T(""status.label"")} x {Count(State.Items)}"));
        }

        [TestMethod]
        public void KeywordsNumbersAndVerbatimStringsHaveTheirOwnSpans()
        {
            Assert.AreEqual(
                @"Delimiter:{ Identifier:item Keyword:is Keyword:null Identifier:n Number:2.5 String:@""a""""b"" Delimiter:}",
                Kinds(@"{item is null || n > 2.5 ? @""a""""b"" : """"}").Replace(@" String:""""", string.Empty));
        }

        [TestMethod]
        public void ATwoWayPathIsCodeButItsEscapeIsText()
        {
            Assert.AreEqual("Delimiter:[ Identifier:Name Delimiter:]", Kinds("[Name]"));
            Assert.AreEqual("Text:[[Name]]", Kinds("[[Name]]"));
            Assert.AreEqual(@"Text:say \""hi\"" {{x}}", Kinds(@"say \""hi\"" {{x}}"));
        }

        [TestMethod]
        public void NothingIsProposedInsideABareBinding()
        {
            Assert.AreEqual(XnlCompletionKind.None, XnlCompletions.At("header { focusable: {IsEd", 25).Kind);
        }

        [TestMethod]
        public void AQuoteInsideAnExpressionDoesNotUnbalanceTheValue()
        {
            string content = "header { text: \"{F('\"')}\" foc";

            Assert.AreEqual(XnlCompletionKind.PropertyName, XnlCompletions.At(content, content.Length).Kind);
        }

        [TestMethod]
        public void ABareBindingDoesNotCloseThePropertyBlock()
        {
            string content = "field<TextField> { text: {Value} place";
            XnlCompletionContext context = XnlCompletions.At(content, content.Length);

            Assert.AreEqual(XnlCompletionKind.PropertyName, context.Kind);
            Assert.AreEqual("TextField", context.TypeName);
        }
    }
}
