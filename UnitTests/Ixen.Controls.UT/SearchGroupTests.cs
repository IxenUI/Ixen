using Ixen.Core;
using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class SearchGroupTests
    {
        private static readonly string[] ARTISTS = { "Abba", "ABC", "Blur" };
        private static readonly string[] ALBUMS = { "Abbey Road", "Abraxas", "Blue" };
        private static readonly string[] TRACKS = { "Bohemian Rhapsody" };

        private VisualElement _root;
        private SearchBox _search;
        private IxenSurface _surface;
        private readonly List<SearchEventArgs> _chosen = new();
        private bool _flat;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            var bar = new VisualElement { Name = "bar" };
            bar.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 300 };
            bar.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 40 };

            _search = new SearchBox { Name = "search" };
            _search.QueryChanged += (sender, e) =>
            {
                string query = _search.Query ?? string.Empty;

                IEnumerable<string> Matching(string[] titles)
                    => query.Length == 0
                        ? new string[0]
                        : titles.Where(title => title.StartsWith(query, System.StringComparison.OrdinalIgnoreCase));

                if (_flat)
                {
                    _search.SetSuggestions(Matching(ALBUMS));
                    return;
                }

                _search.SetSuggestions(new[]
                {
                    new SearchGroup("Artists", Matching(ARTISTS)),
                    new SearchGroup("Albums", Matching(ALBUMS)),
                    new SearchGroup("Tracks", Matching(TRACKS))
                });
            };
            _search.SuggestionChosen += (sender, e) => _chosen.Add(e);

            var elsewhere = new VisualElement { Name = "elsewhere" };
            elsewhere.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 300 };

            bar.AddChild(_search);
            _root.AddChildren(bar, elsewhere);

            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();

            _surface = new IxenSurface(_root) { Styles = styles };

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(600, 500);

        private void Type(string text)
        {
            _surface.Focus(_search.Field);

            foreach (char c in text)
            {
                _surface.TextInput(c.ToString());
            }

            Layout();
        }

        private void Key(Key key)
        {
            _surface.KeyDown(key, KeyModifiers.None);
            Layout();
        }

        private IReadOnlyList<VisualElement> Shown() => _search.Popup.ChildElements[0].ChildElements;

        private static string Describe(VisualElement element)
            => element.TypeName == SearchBox.GROUP_HEADER ? "[" + element.Text + "]" : element.Label;

        private VisualElement Header(string title)
            => Shown().First(element => element.TypeName == SearchBox.GROUP_HEADER && element.Text == title);

        [TestMethod]
        public void EachGroupOpensWithItsTitleAndAnEmptyGroupShowsNothing()
        {
            Type("ab");

            Assert.AreEqual("[Artists],Abba,ABC,[Albums],Abbey Road,Abraxas",
                string.Join(",", Shown().Select(Describe)));
            Assert.AreEqual("Abba,ABC,Abbey Road,Abraxas", string.Join(",", _search.Suggestions));
            Assert.AreEqual("Albums", _search.GroupOf(2));
        }

        [TestMethod]
        public void TheGroupsFollowTheTyping()
        {
            Type("b");

            Assert.AreEqual("[Artists],Blur,[Albums],Blue,[Tracks],Bohemian Rhapsody",
                string.Join(",", Shown().Select(Describe)));
        }

        [TestMethod]
        public void TheArrowsGoOverTheTitles()
        {
            Type("ab");
            Key(Ixen.Core.Input.Key.Down);
            Key(Ixen.Core.Input.Key.Down);
            Key(Ixen.Core.Input.Key.Down);

            Assert.AreEqual(2, _search.Highlighted);
            Assert.IsTrue(Shown()[4].HasState(SearchBox.ACTIVE), "Abbey Road, under the Albums title, is the active row");
            Assert.IsFalse(Header("Albums").HasState(SearchBox.ACTIVE));
        }

        [TestMethod]
        public void AChoiceSaysWhichGroupItCameFrom()
        {
            Type("ab");
            Key(Ixen.Core.Input.Key.Down);
            Key(Ixen.Core.Input.Key.Down);
            Key(Ixen.Core.Input.Key.Down);
            Key(Ixen.Core.Input.Key.Enter);

            Assert.AreEqual(1, _chosen.Count);
            Assert.AreEqual("Abbey Road", _chosen[0].Text);
            Assert.AreEqual(2, _chosen[0].Index);
            Assert.AreEqual("Albums", _chosen[0].Group);
        }

        [TestMethod]
        public void ATitleIsNotAChoice()
        {
            Type("ab");

            VisualElement header = Header("Albums");
            float x = header.X + header.ActualWidth / 2;
            float y = header.Y + header.ActualHeight / 2;

            _surface.PointerDown(x, y, PointerButton.Left);
            _surface.PointerUp(x, y, PointerButton.Left);
            Layout();

            Assert.AreEqual(0, _chosen.Count);
            Assert.IsTrue(_search.IsOpen, "a press on a title is inside the box and closes nothing");
        }

        [TestMethod]
        public void AScreenReaderHearsTheTitlesAsHeadings()
        {
            Type("ab");

            AccessibleNode list = Walk(_surface.BuildAccessibilityTree()).First(n => n.Role == AccessibleRole.List);

            Assert.AreEqual("Heading Artists,ListItem Abba,ListItem ABC,Heading Albums,ListItem Abbey Road,ListItem Abraxas",
                string.Join(",", list.Children.Select(n => n.Role + " " + n.Name)));
        }

        [TestMethod]
        public void AFlatListAfterAGroupedOneHasNoTitles()
        {
            Type("ab");

            _flat = true;
            Type("r");

            Assert.AreEqual("Abraxas", string.Join(",", Shown().Select(Describe)));
            Assert.IsNull(_search.GroupOf(0));
        }

        [TestMethod]
        public void TheThemeSetsTheTitlesApart()
        {
            Type("ab");

            VisualElement header = Header("Artists");
            VisualElement row = Shown()[1];

            Assert.AreEqual(row.ContentX - row.X, header.ContentX - header.X, 0.5f, "a title starts where the suggestions' text starts");
            Assert.AreEqual(row.ActualWidth, header.ActualWidth, 0.5f, "and spans the list like them");
        }

        private static IEnumerable<AccessibleNode> Walk(AccessibleNode node)
        {
            yield return node;

            foreach (AccessibleNode child in node.Children)
            {
                foreach (AccessibleNode descendant in Walk(child))
                {
                    yield return descendant;
                }
            }
        }
    }
}
