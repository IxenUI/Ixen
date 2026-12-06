using Ixen.Core.Language.Base;
using Ixen.Core.Language.Xns;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.UT.StyleScoping
{
    [TestClass]
    public class ReplacedRuleTests
    {
        private static List<LanguageError> Replaced(string source)
        {
            var xns = new XnsSource(source);
            xns.Compile();

            Assert.IsFalse(xns.HasErrors, source);

            return xns.Diagnostics.Where(d => d.Code == LanguageErrorCode.REPLACED_RULE).ToList();
        }

        [TestMethod]
        public void ASecondRuleForTheSameSelectorWarnsOnTheFirst()
        {
            string source = "field {\n    color: #FF0000\n}\n\nfield {\n    width: 10px\n}\n";
            List<LanguageError> warnings = Replaced(source);

            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(LanguageErrorSeverity.Warning, warnings[0].Severity);
            Assert.AreEqual(0, warnings[0].Index);
            Assert.IsTrue(warnings[0].Message.Contains("'field'"), warnings[0].Message);
        }

        [TestMethod]
        public void ASelectorRepeatedInACommaListWarns()
        {
            List<LanguageError> warnings = Replaced(
                "field { color: #FF0000 }\nfield, other { width: 10px }\n");

            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(0, warnings[0].Index);
        }

        [TestMethod]
        public void ThreeRulesGiveTwoWarnings()
        {
            Assert.AreEqual(2, Replaced(
                "#Button { color: #FF0000 }\n#Button { width: 10px }\n#Button { height: 10px }\n").Count);
        }

        [TestMethod]
        public void DifferentStatesScopesAndMediaDoNotWarn()
        {
            Assert.AreEqual(0, Replaced(
                "field { color: #FF0000 }\n"
                + "field:focus { color: #00FF00 }\n"
                + ".field { color: #0000FF }\n"
                + "#field { color: #0000FF }\n"
                + "panel { field { width: 10px } }\n"
                + "@media (max-width: 600px) { field { width: 20px } }\n").Count);
        }

        [TestMethod]
        public void AMixinSharedByTwoRulesDoesNotWarn()
        {
            Assert.AreEqual(0, Replaced(
                "@mixin box { width: 10px }\n"
                + "first { @include box\n color: #FF0000 }\n"
                + "second { @include box\n color: #00FF00 }\n").Count);
        }
    }
}
