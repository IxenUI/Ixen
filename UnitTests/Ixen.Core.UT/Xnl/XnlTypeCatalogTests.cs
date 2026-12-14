using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlTypeCatalogTests
    {
        private sealed class ProjectCatalog : IXnlTypeCatalog
        {
            public IReadOnlyList<string> ElementTypes { get; } = new[] { "Tooltip", "TracksListComponent" };

            public IReadOnlyList<string> PropertiesOf(string typeName)
                => typeName == "Tooltip" ? new[] { "caption", "class", "placement" } : new[] { "class", "slot" };

            public IReadOnlyList<string> ValuesOf(string typeName, string propertyName)
                => typeName == "Tooltip" && propertyName == "placement" ? new[] { "Above", "Below" } : new string[0];
        }

        private static XnlCompletionContext At(string content, IXnlTypeCatalog catalog)
        {
            int caret = content.IndexOf('|');

            return XnlCompletions.At(content.Remove(caret, 1), caret, catalog);
        }

        [TestMethod]
        public void TheTypesComeFromTheCatalog()
        {
            XnlCompletionContext context = At("tip<Too|", new ProjectCatalog());

            Assert.AreEqual(XnlCompletionKind.ElementType, context.Kind);
            CollectionAssert.AreEqual(new[] { "Tooltip", "TracksListComponent" }, context.Items.ToArray());
        }

        [TestMethod]
        public void ATypeCoreDoesNotKnowGetsItsPropertiesFromTheCatalog()
        {
            Assert.IsFalse(XnlCompletions.At("tip<Tooltip> { cap", 18).Items.Contains("caption"));

            XnlCompletionContext context = At("tip<Tooltip> { cap| }", new ProjectCatalog());

            Assert.AreEqual(XnlCompletionKind.PropertyName, context.Kind);
            Assert.AreEqual("Tooltip", context.TypeName);
            CollectionAssert.Contains(context.Items.ToArray(), "caption");
        }

        [TestMethod]
        public void ATypeCoreDoesNotKnowGetsItsValuesFromTheCatalog()
        {
            Assert.AreEqual(XnlCompletionKind.None, XnlCompletions.At("tip<Tooltip> { placement: \"", 27).Kind);

            XnlCompletionContext context = At("tip<Tooltip> { placement: \"|\" }", new ProjectCatalog());

            Assert.AreEqual(XnlCompletionKind.PropertyValue, context.Kind);
            CollectionAssert.AreEqual(new[] { "Above", "Below" }, context.Items.ToArray());
        }

        [TestMethod]
        public void LocatingNeedsNoCatalog()
        {
            XnlCompletionContext located = XnlCompletions.Locate("tip<Tooltip> { placement: \"", 27);

            Assert.AreEqual(XnlCompletionKind.PropertyValue, located.Kind);
            Assert.AreEqual("Tooltip", located.TypeName);
            Assert.AreEqual("placement", located.PropertyName);
            Assert.AreEqual(0, located.Items.Count);
        }

        [TestMethod]
        public void ABindingIsNoPlaceForAValueFromTheCatalog()
        {
            Assert.AreEqual(XnlCompletionKind.None, At("tip<Tooltip> { placement: {Pl| }", new ProjectCatalog()).Kind);
        }
    }
}
