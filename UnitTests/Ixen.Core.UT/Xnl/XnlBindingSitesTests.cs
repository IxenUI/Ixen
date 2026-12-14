using Ixen.Core.Language.Xnl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.UT.Xnl
{
    [TestClass]
    public class XnlBindingSitesTests
    {
        private static List<XnlBindingSite> Sites(string content)
            => XnlBindingSites.In(content, new XnlSource(content).Nodify());

        [TestMethod]
        public void EachBindingIsFoundWhereItIsWritten()
        {
            string content = "title<Text> { text: {Name} click: \"{Play(e)}\" }\nlabel { text: \"Hello {First} and {Last}\" }\nnote { text: \"Hi {Who}!\" }";
            List<XnlBindingSite> sites = Sites(content);

            CollectionAssert.AreEqual(new[] { "Name", "Play(e)", "First", "Last", "Who" }, sites.Select(s => s.Expression).ToArray());

            foreach (XnlBindingSite site in sites)
            {
                Assert.AreEqual(site.Expression, content.Substring(site.Start, site.Expression.Length));
            }

            CollectionAssert.AreEqual(new[] { true, true, false, false, false }, sites.Select(s => s.Whole).ToArray());
            Assert.AreEqual("Text", sites[0].Node.Type);
            Assert.AreEqual("click", sites[1].Parameter.Name);
        }

        [TestMethod]
        public void TwoWayPathsBareAndQuotedAreSitesAndEscapesAreNot()
        {
            List<XnlBindingSite> sites = Sites("field<TextField> { text: [Name] placeholder: \"{{literal}} [[x]]\" }\nother<TextField> { text: \"[Other]\" }");

            CollectionAssert.AreEqual(new[] { "Name", "Other" }, sites.Select(s => s.Expression).ToArray());
            Assert.IsTrue(sites.All(s => s.TwoWay && s.Whole));
        }

        [TestMethod]
        public void ABindingCarriesTheRegionsAroundIt()
        {
            string content = "list {} [\n\t@var total = Albums.Count;\n\t@foreach (var album in Albums) key (album.Id) {\n\t\t@if (album.Big) {\n\t\t\tbig { text: {album.Title} }\n\t\t@} else {\n\t\t\tsmall { text: {total} }\n\t\t@}\n\t@}\n\tlast { text: {total} }\n]";
            List<XnlBindingSite> sites = Sites(content);

            CollectionAssert.AreEqual(
                new[] { "var total = Albums.Count;", "foreach (var album in Albums) {", "if (album.Big) {" },
                sites[0].Scopes.ToArray());
            CollectionAssert.AreEqual(
                new[] { "var total = Albums.Count;", "foreach (var album in Albums) {", "{" },
                sites[1].Scopes.ToArray());
            CollectionAssert.AreEqual(new[] { "var total = Albums.Count;" }, sites[2].Scopes.ToArray());
        }

        [TestMethod]
        public void QualifyingRemembersWhereEachCharacterCameFrom()
        {
            var origins = new List<int>();
            string qualified = XnlExpressions.Qualify("a + Name", id => id == "Name" ? "model" : null, origins);

            Assert.AreEqual("a + model.Name", qualified);
            Assert.AreEqual(qualified.Length, origins.Count);
            Assert.AreEqual(4, origins[qualified.IndexOf("model")]);
            Assert.AreEqual(4, origins[qualified.IndexOf('.')]);
            Assert.AreEqual(4, origins[qualified.IndexOf("Name")]);
            Assert.AreEqual(7, origins[qualified.Length - 1]);
        }
    }
}
