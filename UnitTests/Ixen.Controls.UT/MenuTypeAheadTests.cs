using Ixen.Core;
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
    public class MenuTypeAheadTests
    {
        private IxenSurface _surface;
        private Menu _menu;
        private FakeScheduler _scheduler;
        private readonly List<string> _invoked = new List<string>();

        [TestInitialize]
        public void Setup()
        {
            var root = new VisualElement { Name = "root" };
            root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _menu = new Menu { Name = "menu" };

            foreach (string text in new[] { "Play", "Play next", "Add to queue", "Delete", "Add to playlist", "Show album", "Download" })
            {
                _menu.AddChild(new MenuItem { Text = text, Enabled = text != "Delete" });
            }

            _menu.ItemInvoked += (sender, args) => _invoked.Add(args.Item.Text);

            root.AddChild(_menu);

            _scheduler = new FakeScheduler();
            _surface = new IxenSurface(root) { Styles = new StyleRegistry(), Scheduler = _scheduler };

            _menu.Open = true;
            Layout();
            _menu.FocusFirst();
            Layout();
        }

        private void Layout() => _surface.ComputeLayout(400, 400);

        private void Type(string text)
        {
            foreach (char c in text)
            {
                if (c == ' ')
                {
                    _surface.KeyDown(Key.Space, KeyModifiers.None);
                }

                _surface.TextInput(c.ToString());
                Layout();
            }
        }

        private string Focused => (_surface.FocusedElement as MenuItem)?.Text;

        [TestMethod]
        public void TypingTheStartOfAnEntryFocusesIt()
        {
            Type("sh");

            Assert.AreEqual("Show album", Focused);
            Assert.AreEqual(0, _invoked.Count, "typing moves the focus, it chooses nothing");
        }

        [TestMethod]
        public void TheSameLetterAgainGoesToTheNextEntryWithIt()
        {
            Type("p");
            Assert.AreEqual("Play next", Focused, "the focus was on Play, so one p moves on");

            Type("p");
            Assert.AreEqual("Play", Focused, "and comes round again");
        }

        [TestMethod]
        public void ASpaceInsideASearchContinuesItInsteadOfChoosing()
        {
            Type("add to p");

            Assert.AreEqual("Add to playlist", Focused);
            Assert.AreEqual(0, _invoked.Count, "without it the first space would have chosen Add to queue");
            Assert.IsTrue(_menu.Open);
        }

        [TestMethod]
        public void ASpaceOnItsOwnStillChooses()
        {
            _surface.KeyDown(Key.Space, KeyModifiers.None);
            Layout();

            CollectionAssert.AreEqual(new[] { "Play" }, _invoked);
        }

        [TestMethod]
        public void ADisabledEntryIsPassedOver()
        {
            Type("d");

            Assert.AreEqual("Download", Focused, "Delete comes first but is disabled, and a search stopped there would go nowhere");
        }

        [TestMethod]
        public void APauseStartsANewSearch()
        {
            Type("a");
            Assert.AreEqual("Add to queue", Focused);

            _scheduler.Tick();
            Type("s");

            Assert.AreEqual("Show album", Focused, "\"as\" matches nothing; after the pause it is \"s\"");
        }
    }
}
