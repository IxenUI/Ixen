using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlSegmentTests
    {
        private static string Model(string identifier)
            => identifier == "Title" || identifier == "Count" || identifier == "Pick" ? "model" : null;

        [TestMethod]
        public void EachQualifiedMemberStartsASegmentAtItsOwnPlace()
        {
            string expression = "Pick(item, Title).Name + Count";
            List<XnlSegment> segments = XnlExpressions.Segments(expression, Model);

            CollectionAssert.AreEqual(
                new[] { "model.Pick(item, ", "model.Title).Name + ", "model.Count" },
                segments.Select(s => s.Text).ToArray());

            foreach (XnlSegment segment in segments)
            {
                Assert.AreEqual("model.".Length, segment.Lead);
                Assert.AreEqual(expression.Substring(segment.Origin, segment.SourceLength), segment.Text.Substring(segment.Lead));
            }
        }

        [TestMethod]
        public void AnExpressionThatStartsWithoutAMemberKeepsItsHead()
        {
            string expression = "item.Title + Count";
            List<XnlSegment> segments = XnlExpressions.Segments(expression, Model);

            Assert.AreEqual(2, segments.Count);
            Assert.AreEqual("item.Title + ", segments[0].Text);
            Assert.AreEqual(0, segments[0].Lead);
            Assert.AreEqual(0, segments[0].Origin);
            Assert.AreEqual("model.Count", segments[1].Text);
            Assert.AreEqual(expression.IndexOf("Count"), segments[1].Origin);
        }

        [TestMethod]
        public void TheSegmentsGiveBackTheQualifiedExpression()
        {
            string expression = "Title == \"Count\" ? Count : 0";

            Assert.AreEqual(
                XnlExpressions.Qualify(expression, Model),
                string.Concat(XnlExpressions.Segments(expression, Model).Select(s => s.Text)));
        }
    }
}
