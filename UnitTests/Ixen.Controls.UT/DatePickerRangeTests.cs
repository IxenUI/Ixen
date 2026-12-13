using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using System.Linq;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class DatePickerRangeTests
    {
        private static readonly DateTime JUNE = new DateTime(2024, 6, 12);

        private VisualElement _root;
        private DatePicker _picker;
        private IxenSurface _surface;
        private int _starts;
        private int _ends;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _picker = new DatePicker
            {
                Name = "stay",
                Culture = CultureInfo.InvariantCulture,
                Format = "yyyy-MM-dd",
                Placeholder = "when",
                SelectsRange = true
            };

            _picker.RangeStartChanged += (sender, args) => _starts++;
            _picker.RangeEndChanged += (sender, args) => _ends++;

            _root.AddChild(_picker);

            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();

            _surface = new IxenSurface(_root) { Styles = styles };

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(500, 500);

        private DatePickerDay Day(DateTime date) => _picker.Days.FirstOrDefault(day => day.Date == date.Date);

        private void OpenOnJune()
        {
            _picker.RangeStart = JUNE;
            _picker.Open();
            Layout();
        }

        private void Key(Key key)
        {
            _surface.KeyDown(key, KeyModifiers.None);
            Layout();
        }

        [TestMethod]
        public void TwoClicksMakeARangeAndCloseIt()
        {
            OpenOnJune();

            Day(JUNE.AddDays(2)).PerformClick();

            Assert.IsTrue(_picker.IsOpen, "the first click only starts the range");
            Assert.IsTrue(_picker.IsPickingRangeEnd);
            Assert.AreEqual(JUNE, _picker.RangeStart, "and changes nothing until the second");

            Day(JUNE.AddDays(6)).PerformClick();

            Assert.AreEqual(JUNE.AddDays(2), _picker.RangeStart);
            Assert.AreEqual(JUNE.AddDays(6), _picker.RangeEnd);
            Assert.IsFalse(_picker.IsOpen);
            Assert.AreEqual("2024-06-14 – 2024-06-18", _picker.DisplayText);
            Assert.AreEqual(1, _starts);
            Assert.AreEqual(1, _ends);
        }

        [TestMethod]
        public void ASecondClickBeforeTheFirstSwapsThem()
        {
            OpenOnJune();

            Day(JUNE.AddDays(6)).PerformClick();
            Day(JUNE.AddDays(1)).PerformClick();

            Assert.AreEqual(JUNE.AddDays(1), _picker.RangeStart);
            Assert.AreEqual(JUNE.AddDays(6), _picker.RangeEnd);
        }

        [TestMethod]
        public void TheDaysBetweenAreMarked()
        {
            _picker.RangeStart = JUNE;
            _picker.RangeEnd = JUNE.AddDays(3);
            _picker.Open();
            Layout();

            Assert.IsTrue(Day(JUNE).HasState(DatePickerDay.RANGE_START));
            Assert.IsTrue(Day(JUNE).HasState(DatePickerDay.SELECTED));
            Assert.IsTrue(Day(JUNE.AddDays(1)).HasState(DatePickerDay.IN_RANGE));
            Assert.IsTrue(Day(JUNE.AddDays(2)).HasState(DatePickerDay.IN_RANGE));
            Assert.IsTrue(Day(JUNE.AddDays(3)).HasState(DatePickerDay.RANGE_END));
            Assert.IsFalse(Day(JUNE.AddDays(3)).HasState(DatePickerDay.IN_RANGE));
            Assert.IsFalse(Day(JUNE.AddDays(4)).HasState(DatePickerDay.IN_RANGE));
            Assert.AreEqual(0, _starts + _ends, "assignments raise nothing");
        }

        [TestMethod]
        public void HoveringPreviewsTheRangeWhileTheEndIsBeingPicked()
        {
            OpenOnJune();

            Day(JUNE).PerformClick();

            DatePickerDay target = Day(JUNE.AddDays(4));

            _surface.PointerMove(target.X + target.ActualWidth / 2, target.Y + target.ActualHeight / 2);
            Layout();

            Assert.IsTrue(Day(JUNE.AddDays(2)).HasState(DatePickerDay.IN_RANGE));
            Assert.IsTrue(target.HasState(DatePickerDay.RANGE_END));
            Assert.IsNull(_picker.RangeEnd, "a preview is not a value");
        }

        [TestMethod]
        public void TheKeysPickARangeToo()
        {
            OpenOnJune();
            _surface.Focus(_picker);

            Key(Ixen.Core.Input.Key.Enter);
            Key(Ixen.Core.Input.Key.Right);
            Key(Ixen.Core.Input.Key.Down);

            Assert.AreEqual(JUNE.AddDays(8), _picker.Cursor);
            Assert.IsTrue(Day(JUNE.AddDays(8)).HasState(DatePicker.HIGHLIGHTED));
            Assert.IsTrue(Day(JUNE.AddDays(4)).HasState(DatePickerDay.IN_RANGE), "the keys preview as the pointer does");

            Key(Ixen.Core.Input.Key.Space);

            Assert.AreEqual(JUNE, _picker.RangeStart);
            Assert.AreEqual(JUNE.AddDays(8), _picker.RangeEnd);
            Assert.IsFalse(_picker.IsOpen);
        }

        [TestMethod]
        public void EscapeDropsAHalfPickedRange()
        {
            _picker.RangeStart = JUNE;
            _picker.RangeEnd = JUNE.AddDays(2);
            _picker.Open();
            Layout();
            _surface.Focus(_picker);

            Day(JUNE.AddDays(10)).PerformClick();
            Key(Ixen.Core.Input.Key.Escape);

            Assert.IsFalse(_picker.IsOpen);
            Assert.IsFalse(_picker.IsPickingRangeEnd);
            Assert.AreEqual(JUNE, _picker.RangeStart);
            Assert.AreEqual(JUNE.AddDays(2), _picker.RangeEnd);

            _picker.Open();
            Layout();

            Assert.IsTrue(Day(JUNE.AddDays(1)).HasState(DatePickerDay.IN_RANGE), "the old range shows again");
        }

        [TestMethod]
        public void TheEndsReadInOrderWhateverTheAssignmentOrder()
        {
            _picker.RangeEnd = JUNE;
            _picker.RangeStart = JUNE.AddDays(5);

            Assert.AreEqual(JUNE, _picker.RangeStart);
            Assert.AreEqual(JUNE.AddDays(5), _picker.RangeEnd);
            Assert.AreEqual("2024-06-12 – 2024-06-17", _picker.DisplayText);
        }

        [TestMethod]
        public void DaysOutsideTheLimitsCannotEndARange()
        {
            _picker.Maximum = JUNE.AddDays(3);
            OpenOnJune();

            Day(JUNE).PerformClick();
            Day(JUNE.AddDays(5)).PerformClick();

            Assert.IsTrue(_picker.IsPickingRangeEnd, "a disabled day ends nothing");
            Assert.IsNull(_picker.RangeEnd);
        }

        [TestMethod]
        public void TheThemeShadesTheDaysBetween()
        {
            _picker.RangeStart = JUNE;
            _picker.RangeEnd = JUNE.AddDays(3);
            _picker.Open();
            Layout();

            DatePickerDay inside = Day(JUNE.AddDays(1));
            DatePickerDay outside = Day(JUNE.AddDays(5));

            Assert.AreEqual("#DatePickerDay:inrange", _surface.ExplainStyles(inside).WinnerOf("background")?.Selector,
                "a day inside the range is shaded");
            Assert.IsNull(_surface.ExplainStyles(outside).WinnerOf("background"), "one outside it is not");
            Assert.AreEqual("#DatePickerDay:highlighted", _surface.ExplainStyles(Day(_picker.Cursor)).WinnerOf("border")?.Selector,
                "and the keyboard's day carries a ring");
        }
    }
}
