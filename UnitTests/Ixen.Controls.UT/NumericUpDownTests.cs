using Ixen.Core;
using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class NumericUpDownTests
    {
        private VisualElement _root;
        private NumericUpDown _number;
        private IxenSurface _surface;
        private FakeScheduler _scheduler;
        private int _changes;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _number = new NumericUpDown { Name = "number" };
            _number.ValueChanged += (sender, e) => _changes++;

            var elsewhere = new VisualElement { Name = "elsewhere", Focusable = true };
            elsewhere.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 100 };

            _root.AddChildren(_number, elsewhere);

            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();

            _scheduler = new FakeScheduler();
            _surface = new IxenSurface(_root) { Styles = styles, Scheduler = _scheduler };

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(600, 400);

        private void Type(string text)
        {
            _surface.Focus(_number.Field);
            _number.Field.SelectAll();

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

        private void Down(VisualElement element)
        {
            _surface.PointerDown(element.X + (element.ActualWidth / 2), element.Y + (element.ActualHeight / 2), PointerButton.Left);
            Layout();
        }

        private void Up(VisualElement element)
        {
            _surface.PointerUp(element.X + (element.ActualWidth / 2), element.Y + (element.ActualHeight / 2), PointerButton.Left);
            Layout();
        }

        [TestMethod]
        public void ATypedNumberIsTakenOnEnter()
        {
            Type("42");

            Assert.AreEqual(0, _number.Value, "nothing is taken while typing");

            Key(Ixen.Core.Input.Key.Enter);

            Assert.AreEqual(42, _number.Value);
            Assert.AreEqual(1, _changes);
            Assert.AreEqual(_number.Format(42), _number.Field.Text);
        }

        [TestMethod]
        public void NonsenseGoesBackToTheValue()
        {
            _number.Value = 5;
            Layout();

            Type("abc");
            Key(Ixen.Core.Input.Key.Enter);

            Assert.AreEqual(5, _number.Value);
            Assert.AreEqual(_number.Format(5), _number.Field.Text);
            Assert.AreEqual(0, _changes);
        }

        [TestMethod]
        public void LeavingTheFieldTakesWhatWasTyped()
        {
            Type("17");

            _surface.Focus(_root.FindByName("elsewhere"));
            Layout();

            Assert.AreEqual(17, _number.Value);
            Assert.AreEqual(1, _changes);
            Assert.IsFalse(_number.HasState(NumericUpDown.EDITING));
        }

        [TestMethod]
        public void TheArrowsStepWithinTheBounds()
        {
            _number.Minimum = 0;
            _number.Maximum = 3;

            Type("1");
            Key(Ixen.Core.Input.Key.Up);

            Assert.AreEqual(2, _number.Value, "the typed 1 is taken, then stepped");

            Key(Ixen.Core.Input.Key.Up);
            Key(Ixen.Core.Input.Key.Up);
            Key(Ixen.Core.Input.Key.Up);

            Assert.AreEqual(3, _number.Value);
            Assert.AreEqual(3, _changes, "1, 2 and 3: a step that cannot move raises nothing");

            Key(Ixen.Core.Input.Key.PageDown);

            Assert.AreEqual(0, _number.Value);
        }

        [TestMethod]
        public void AnAssignmentShowsTheValueAndRaisesNothing()
        {
            _number.Decimals = 1;
            _number.Value = 2.26;
            Layout();

            Assert.AreEqual(2.3, _number.Value, 1e-9);
            Assert.AreEqual(_number.Format(2.3), _number.Field.Text);
            Assert.AreEqual(0, _changes);
        }

        [TestMethod]
        public void PressingAButtonStepsOnceAndLeavesTheFocusInTheField()
        {
            _surface.Focus(_number.Field);
            Layout();

            Down(_number.IncreaseButton);
            Up(_number.IncreaseButton);

            Assert.AreEqual(1, _number.Value, "the press steps, the click that follows does not step again");
            Assert.AreEqual(_number.Field, _surface.FocusedElement);

            Down(_number.DecreaseButton);
            Up(_number.DecreaseButton);
            Down(_number.DecreaseButton);
            Up(_number.DecreaseButton);

            Assert.AreEqual(-1, _number.Value);
        }

        [TestMethod]
        public void HoldingAButtonRepeatsUntilItIsReleased()
        {
            Down(_number.IncreaseButton);

            _scheduler.Tick();
            _scheduler.Tick();
            _scheduler.Tick();

            Assert.AreEqual(3, _number.Value, "one on the press, then the delay, then two repeats");

            Up(_number.IncreaseButton);

            _scheduler.Tick();
            _scheduler.Tick();

            Assert.AreEqual(3, _number.Value);
        }

        [TestMethod]
        public void AScreenReaderCanPressTheButtonsAndSetTheValue()
        {
            _number.IncreaseButton.PerformClick();
            _number.IncreaseButton.PerformClick();

            Assert.AreEqual(2, _number.Value);

            ((IAccessibleRange)_number).SetValue(9);

            Assert.AreEqual(9, _number.Value);
            Assert.AreEqual(3, _changes);
        }
    }
}
