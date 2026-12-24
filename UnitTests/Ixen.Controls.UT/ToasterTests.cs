using Ixen.Core;
using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class ToasterTests
    {
        private const int WIDTH = 600;
        private const int HEIGHT = 400;

        private VisualElement _root;
        private Toaster _toaster;
        private IxenSurface _surface;
        private FakeScheduler _scheduler;
        private int _dismissed;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            var page = new VisualElement { Name = "page" };
            page.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = HEIGHT };

            _toaster = new Toaster { Name = "toaster" };
            _toaster.Dismissed += (sender, e) => _dismissed++;

            _root.AddChildren(page, _toaster);

            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();

            _scheduler = new FakeScheduler();
            _surface = new IxenSurface(_root) { Styles = styles, Scheduler = _scheduler, ReducedMotion = true };

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(WIDTH, HEIGHT);

        private VisualElement Toast => _toaster.Toasts[0];

        private static float CentreX(VisualElement toast) => toast.X + toast.ActualWidth / 2;

        private static float CentreY(VisualElement toast) => toast.Y + toast.ActualHeight / 2;

        private static bool Visible(VisualElement toast)
            => toast.Parent != null && toast.Y >= 0 && toast.Y + toast.ActualHeight <= HEIGHT;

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

        private bool Announced(string text)
            => Walk(_surface.BuildAccessibilityTree()).Any(node => node.Name == text || node.Value == text);

        private void Click(float x, float y)
        {
            _surface.PointerDown(x, y, PointerButton.Left);
            _surface.PointerUp(x, y, PointerButton.Left);
            Layout();
        }

        [TestMethod]
        public void AToastAppearsAtTheBottomCentreAndIsAnnounced()
        {
            _toaster.Show("Added to Road trip");
            Layout();

            Assert.IsTrue(_toaster.IsShowing);
            Assert.IsTrue(Toast.HasState(Toaster.SHOWN));
            Assert.IsTrue(Visible(Toast), "on screen once shown: y = " + Toast.Y);
            Assert.AreEqual(WIDTH / 2f, CentreX(Toast), 1f, "centred");
            Assert.AreEqual(HEIGHT - 24, Toast.Y + Toast.ActualHeight, 1f, "24 units above the bottom");
            Assert.AreEqual(LiveRegionKind.Polite, Toast.ChildElements[0].LiveRegion,
                "a screen reader hears it without the focus moving");
            Assert.IsTrue(Announced("Added to Road trip"));
        }

        [TestMethod]
        public void TheStackItSitsInLetsClicksThroughBesideIt()
        {
            var below = new VisualElement { Name = "below" };
            int clicks = 0;
            below.PointerClick += (sender, args) => clicks++;
            below.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = HEIGHT };
            ((VisualElement)_root.ChildElements[0]).AddChild(below);

            _toaster.Show("Added to Road trip");
            Layout();

            Click(10, Toast.Y + 2);

            Assert.AreEqual(1, clicks, "the stack spans the window's width to place its toasts, and must not swallow clicks beside them");
        }

        [TestMethod]
        public void BeforeAndAfterItIsNeitherSeenHitNorRead()
        {
            Assert.IsFalse(Announced("Added to Road trip"));

            _toaster.Show("Added to Road trip");
            Layout();

            VisualElement toast = Toast;
            float x = CentreX(toast);
            float y = CentreY(toast);

            _toaster.Dismiss();
            Layout();

            Assert.IsFalse(Visible(toast));
            Assert.IsFalse(Announced("Added to Road trip"), "a dismissed toast is not left for a screen reader to find");
            Assert.AreNotSame(toast, _surface.HitTest(x, y));
        }

        [TestMethod]
        public void ItGoesAwayByItselfAfterItsDuration()
        {
            _toaster.Show("Saved");
            Layout();

            _scheduler.FireAll();
            Layout();

            Assert.IsFalse(_toaster.IsShowing);
            Assert.AreEqual(1, _dismissed);
        }

        [TestMethod]
        public void ToastsWaitTheirTurn()
        {
            _toaster.Show("first");
            _toaster.Show("second");
            _toaster.Show("third");

            Assert.AreEqual("first", _toaster.Message);
            Assert.AreEqual(2, _toaster.Pending);

            _scheduler.FireAll();

            Assert.AreEqual("second", _toaster.Message, "the next one comes up as the first goes");

            _scheduler.FireAll();
            _scheduler.FireAll();

            Assert.IsFalse(_toaster.IsShowing);
            Assert.AreEqual(3, _dismissed);
        }

        [TestMethod]
        public void SeveralToastsStackInTheCornerAskedFor()
        {
            _toaster.MaxVisible = 0;
            _toaster.Placement = ToastPlacement.TopRight;

            _toaster.Show("first");
            _toaster.Show("a much longer second message");
            _toaster.Show("third");
            Layout();

            IReadOnlyList<VisualElement> toasts = _toaster.Toasts;

            Assert.AreEqual(3, toasts.Count);
            Assert.AreEqual(0, _toaster.Pending);
            CollectionAssert.AreEqual(new[] { "first", "a much longer second message", "third" }, _toaster.Messages.ToArray());
            Assert.AreEqual(24f, toasts[0].Y, 1f, "the first is 24 units below the top");

            foreach (VisualElement toast in toasts)
            {
                Assert.AreEqual(WIDTH - 24f, toast.X + toast.ActualWidth, 1f, "each one 24 units from the right edge, whatever its width");
            }

            Assert.AreNotEqual(toasts[0].ActualWidth, toasts[1].ActualWidth, 1f, "otherwise the right alignment proves nothing");
            Assert.AreEqual(toasts[0].Y + toasts[0].ActualHeight + 8, toasts[1].Y, 1f, "the next one under it, 8 units apart");
            Assert.AreEqual(toasts[1].Y + toasts[1].ActualHeight + 8, toasts[2].Y, 1f);
        }

        [TestMethod]
        public void WhenOneGoesTheOthersCloseTheGap()
        {
            _toaster.MaxVisible = 0;
            _toaster.Placement = ToastPlacement.TopRight;

            _toaster.Show("first");
            _toaster.Show("second");
            _toaster.Show("third");
            Layout();

            VisualElement second = _toaster.Toasts[1];
            VisualElement third = _toaster.Toasts[2];
            float place = second.Y;

            _toaster.Dismiss(second);
            Layout();

            Assert.IsNull(second.Parent, "gone from the stack, not left as an invisible hole");
            Assert.AreEqual(place, third.Y, 1f, "the third moves up into its place");
            CollectionAssert.AreEqual(new[] { "first", "third" }, _toaster.Messages.ToArray());
        }

        [TestMethod]
        public void TheBottomCornersStackUpwardsFromTheEdge()
        {
            _toaster.MaxVisible = 0;
            _toaster.Placement = ToastPlacement.BottomLeft;

            _toaster.Show("first");
            _toaster.Show("second");
            Layout();

            IReadOnlyList<VisualElement> toasts = _toaster.Toasts;

            Assert.AreEqual(24f, toasts[0].X, 1f);
            Assert.AreEqual(24f, toasts[1].X, 1f);
            Assert.AreEqual(HEIGHT - 24f, toasts[1].Y + toasts[1].ActualHeight, 1f, "the newest sits on the edge");
            Assert.IsTrue(toasts[0].Y < toasts[1].Y);
        }

        [TestMethod]
        public void BeyondTheLimitTheyWait()
        {
            _toaster.MaxVisible = 2;

            _toaster.Show("first");
            _toaster.Show("second");
            _toaster.Show("third");

            Assert.AreEqual(2, _toaster.Toasts.Count);
            Assert.AreEqual(1, _toaster.Pending);

            _toaster.Dismiss();

            CollectionAssert.AreEqual(new[] { "second", "third" }, _toaster.Messages.ToArray());
        }

        [TestMethod]
        public void EachToastCanHaveItsOwnDurationOrNone()
        {
            _toaster.MaxVisible = 0;

            _toaster.Show("Torrent added", ToastKind.Success, 2000);
            _toaster.Show("Could not reach the server", ToastKind.Error, 0);
            Layout();

            _scheduler.FireAll();
            Layout();

            CollectionAssert.AreEqual(new[] { "Could not reach the server" }, _toaster.Messages.ToArray(),
                "a toast with no duration stays until someone takes it away");
        }

        [TestMethod]
        public void AClickClosesItWhenTheToasterSaysSo()
        {
            _toaster.Show("Config saved", ToastKind.Success, 0);
            Layout();

            Click(CentreX(Toast), CentreY(Toast));

            Assert.IsTrue(_toaster.IsShowing, "by default a click does nothing");

            _toaster.DismissOnClick = true;
            Layout();

            Assert.IsTrue(Toast.HasState(Toaster.CLOSABLE));

            Click(CentreX(Toast), CentreY(Toast));

            Assert.IsFalse(_toaster.IsShowing);
            Assert.AreEqual(1, _dismissed);
        }

        [TestMethod]
        public void AClickOnTheActionRunsItOnceEvenWhenAClickCloses()
        {
            _toaster.DismissOnClick = true;

            int undone = 0;
            _toaster.Show("Removed from library", "Undo", () => undone++);
            Layout();

            VisualElement action = Toast.ChildElements[1];

            Click(CentreX(action), CentreY(action));

            Assert.AreEqual(1, undone);
            Assert.AreEqual(1, _dismissed);
        }

        [TestMethod]
        public void TheKindColoursIt()
        {
            _toaster.MaxVisible = 0;

            _toaster.Show("neutral");
            _toaster.Show("done", ToastKind.Success);
            _toaster.Show("careful", ToastKind.Warning);
            _toaster.Show("failed", ToastKind.Error);
            Layout();

            IReadOnlyList<VisualElement> toasts = _toaster.Toasts;

            Assert.IsTrue(toasts[3].HasState("error"));

            string[] grounds = toasts.Select(toast => _surface.ExplainStyles(toast).ComputedValueOf(StyleIdentifier.BACKGROUND)).ToArray();

            Assert.AreEqual("#FF2F9E44", grounds[1]);
            Assert.AreEqual("#FFF59F00", grounds[2]);
            Assert.AreEqual("#FFE03131", grounds[3]);
            Assert.AreEqual(4, grounds.Distinct().Count(), "and the neutral one keeps the theme's own ground");
        }

        [TestMethod]
        public void ItFadesInAfterAFrameAndFadesOutBeforeLeavingItsPlace()
        {
            _surface.ReducedMotion = false;

            _toaster.Show("Saved");
            Layout();

            VisualElement toast = Toast;

            Assert.IsFalse(toast.HasState(Toaster.SHOWN),
                "its first frame is drawn transparent, or there is nothing for the opacity to fade from");

            Layout();
            Layout();

            Assert.IsTrue(toast.HasState(Toaster.SHOWN));

            _toaster.Dismiss();
            Layout();

            Assert.AreSame(_toaster.Stack, toast.Parent, "it keeps its place while it fades");
            Assert.IsFalse(toast.HasState(Toaster.SHOWN));
            Assert.IsFalse(Announced("Saved"), "but is already gone for a screen reader");
            Assert.AreNotSame(toast, _surface.HitTest(CentreX(toast), CentreY(toast)));

            _scheduler.FireAll();
            Layout();

            Assert.IsNull(toast.Parent);
        }

        [TestMethod]
        public void APointerRestingOnItHoldsIt()
        {
            _toaster.Show("Removed from library", "Undo");
            Layout();

            _surface.PointerMove(CentreX(Toast), CentreY(Toast));
            Layout();
            _scheduler.FireAll();

            Assert.IsTrue(_toaster.IsShowing, "nobody reads a toast that leaves from under the pointer");

            _surface.PointerMove(10, 10);
            Layout();
            _scheduler.FireAll();

            Assert.IsFalse(_toaster.IsShowing, "and it leaves once the pointer has gone");
        }

        [TestMethod]
        public void OnlyTheToastUnderThePointerIsHeld()
        {
            _toaster.MaxVisible = 0;

            _toaster.Show("first");
            _toaster.Show("second");
            Layout();

            VisualElement second = _toaster.Toasts[1];

            _surface.PointerMove(CentreX(second), CentreY(second));
            Layout();
            _scheduler.FireAll();

            CollectionAssert.AreEqual(new[] { "second" }, _toaster.Messages.ToArray());
        }

        [TestMethod]
        public void TheActionRunsOnceAndTakesTheToastAway()
        {
            int undone = 0;
            _toaster.Show("Removed from library", "Undo", () => undone++);
            Layout();

            VisualElement action = Toast.ChildElements[1];

            Assert.AreEqual("Undo", action.Text);

            Click(CentreX(action), CentreY(action));

            Assert.AreEqual(1, undone);
            Assert.IsFalse(_toaster.IsShowing);
        }

        [TestMethod]
        public void AToastWithoutAnActionOffersNone()
        {
            _toaster.Show("Saved");
            Layout();

            Assert.AreEqual(1, Toast.ChildElements.Count, "no tab stop to an invisible button");
        }

        [TestMethod]
        public void AFocusedActionIsNotTakenAway()
        {
            _toaster.Show("Removed from library", "Undo");
            Layout();

            _surface.Focus(Toast.ChildElements[1]);
            _scheduler.FireAll();

            Assert.IsTrue(_toaster.IsShowing, "the keyboard user reaching for Undo keeps it");
        }

        [TestMethod]
        public void WithoutASchedulerItStaysUntilDismissed()
        {
            _surface.Scheduler = null;

            _toaster.Show("Saved");
            Layout();

            Assert.IsTrue(_toaster.IsShowing);

            _toaster.Dismiss();

            Assert.IsFalse(_toaster.IsShowing);
        }

        [TestMethod]
        public void DismissingAllEmptiesTheQueueToo()
        {
            _toaster.Show("first");
            _toaster.Show("second");

            _toaster.DismissAll();

            Assert.IsFalse(_toaster.IsShowing);
            Assert.AreEqual(0, _toaster.Pending);
        }
    }
}
