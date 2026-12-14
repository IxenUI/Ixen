using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlCallTests
    {
        [TestMethod]
        public void TheOpenCallAndItsArgumentAreFound()
        {
            XnlCall call = XnlExpressions.CallAt("ClickTrack(track, ");

            Assert.AreEqual("ClickTrack", call.Name);
            Assert.AreEqual(0, call.NameStart);
            Assert.AreEqual(1, call.Argument);
        }

        [TestMethod]
        public void TheInnermostOpenCallWinsAndClosedOnesAreSkipped()
        {
            XnlCall call = XnlExpressions.CallAt("Play(Find(a, b), State.Pick(x");

            Assert.AreEqual("Pick", call.Name);
            Assert.AreEqual("Play(Find(a, b), State.".Length, call.NameStart);
            Assert.AreEqual(0, call.Argument);

            Assert.AreEqual(1, XnlExpressions.CallAt("Play(Find(a, b), ").Argument);
        }

        [TestMethod]
        public void CommasInStringsAndCollectionsDoNotCount()
        {
            Assert.AreEqual(1, XnlExpressions.CallAt("T(\"a, b\", new[] { 1, 2 }").Argument);
            Assert.AreEqual(0, XnlExpressions.CallAt("T(\"a, b").Argument);
        }

        [TestMethod]
        public void ParenthesesThatCallNothingAreNotACall()
        {
            Assert.IsNull(XnlExpressions.CallAt("(a + b"));
            Assert.IsNull(XnlExpressions.CallAt("Play()"));
        }
    }
}
