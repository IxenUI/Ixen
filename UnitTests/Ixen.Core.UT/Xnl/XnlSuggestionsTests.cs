using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlSuggestionsTests
    {
        private static readonly string[] PROPERTIES = { "caption", "placement", "class", "content", "description", "label" };

        [TestMethod]
        public void ASwapOfTwoLettersCostsOne()
        {
            Assert.AreEqual(1, XnlSuggestions.Distance("captoin", "caption"));
            Assert.AreEqual(2, XnlSuggestions.Distance("captn", "caption"));
        }

        [TestMethod]
        public void TheNearestNamesComeFirstAndFarOnesAreLeftOut()
        {
            CollectionAssert.AreEqual(new[] { "caption" }, XnlSuggestions.Closest("captoin", PROPERTIES).ToArray());
            CollectionAssert.AreEqual(new[] { "label" }, XnlSuggestions.Closest("Lable", PROPERTIES).ToArray());
            Assert.AreEqual(0, XnlSuggestions.Closest("zzz", PROPERTIES).Count);
        }

        [TestMethod]
        public void AShortWordAllowsOneMistakeOnly()
        {
            CollectionAssert.AreEqual(new[] { "e" }, XnlSuggestions.Closest("f", new[] { "e", "ex" }).ToArray());
            Assert.AreEqual(0, XnlSuggestions.Closest("tx", new[] { "ab" }).Count);
        }

        [TestMethod]
        public void AtMostThreeAreProposedTheExactWordNever()
        {
            string[] names = { "item1", "item2", "item3", "item4", "item" };

            Assert.AreEqual(3, XnlSuggestions.Closest("item", names).Count);
            Assert.IsFalse(XnlSuggestions.Closest("item", names).Contains("item"));
        }
    }
}
