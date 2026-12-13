using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class DatePickerTests
    {
        private const int VIEWPORT = 400;

        private static readonly DateTime JUNE = new DateTime(2024, 6, 12);

        private VisualElement _root;
        private DatePicker _picker;
        private IxenSurface _surface;
        private int _changed;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _picker = new DatePicker
            {
                Name = "date",
                Culture = CultureInfo.InvariantCulture,
                Format = "yyyy-MM-dd",
                Placeholder = "pick a day"
            };

            _root.AddChild(_picker);

            _changed = 0;
            _picker.ValueChanged += (sender, args) => _changed++;

            _surface = new IxenSurface(_root) { Styles = new StyleRegistry() };

            Layout();
        }

        private void Layout() => _surface.ComputeLayout(VIEWPORT, VIEWPORT);

        private DatePickerDay DayShowing(DateTime date)
        {
            foreach (DatePickerDay day in _picker.Days)
            {
                if (day.Date == date.Date)
                {
                    return day;
                }
            }

            return null;
        }

        [TestMethod]
        public void WithNoValueItShowsItsPlaceholder()
        {
            Assert.AreEqual("pick a day", _picker.DisplayText);
            Assert.IsNull(_picker.Value);
        }

        [TestMethod]
        public void AValueIsFormattedByTheFormatAndTheCulture()
        {
            _picker.Value = JUNE;

            Assert.AreEqual("2024-06-12", _picker.DisplayText);

            _picker.Format = "MMMM d, yyyy";

            Assert.AreEqual("June 12, 2024", _picker.DisplayText);
        }

        [TestMethod]
        public void AssigningTheValueDoesNotRaiseTheChange()
        {
            _picker.Value = JUNE;

            Assert.AreEqual(0, _changed,
                "the two-way contract: {Property}Changed fires on a user edit only, or Bind's own "
                + "assignment would re-enter ApplyBindings and throw");
        }

        [TestMethod]
        public void ButPickingADayDoes()
        {
            _picker.Open();
            _picker.ShowMonth(JUNE);
            DayShowing(JUNE.AddDays(3)).PerformClick();

            Assert.AreEqual(1, _changed);
            Assert.AreEqual(JUNE.AddDays(3), _picker.Value);
        }

        [TestMethod]
        public void TheGridAlwaysHasSixWeeksSoThePopupNeverResizes()
        {
            Assert.AreEqual(DatePicker.WEEKS * DatePicker.DAYS_IN_WEEK, _picker.Days.Count);

            _picker.ShowMonth(new DateTime(2024, 2, 1));
            int february = _picker.Days.Count;

            _picker.ShowMonth(new DateTime(2024, 8, 1));

            Assert.AreEqual(february, _picker.Days.Count,
                "a month that spans five rows and one that spans six must give the same box, or "
                + "the calendar jumps under the pointer as you page through it");
        }

        [TestMethod]
        public void TheMonthStartsOnTheCulturesFirstDayOfWeek()
        {
            _picker.ShowMonth(JUNE);

            Assert.AreEqual(DayOfWeek.Sunday, _picker.Culture.DateTimeFormat.FirstDayOfWeek);
            Assert.AreEqual(DayOfWeek.Sunday, _picker.Days[0].Date.DayOfWeek);
            Assert.AreEqual(new DateTime(2024, 5, 26), _picker.Days[0].Date,
                "June 2024 opens on a Saturday, so the grid starts on the Sunday before it");
        }

        [TestMethod]
        public void AndOnAMondayCultureItStartsOnTheMonday()
        {
            _picker.Culture = CultureInfo.GetCultureInfo("fr-FR");
            _picker.ShowMonth(JUNE);

            Assert.AreEqual(DayOfWeek.Monday, _picker.Days[0].Date.DayOfWeek);
            Assert.AreEqual(new DateTime(2024, 5, 27), _picker.Days[0].Date);
        }

        [TestMethod]
        public void ADayFromAnotherMonthSaysSo()
        {
            _picker.ShowMonth(JUNE);

            Assert.IsTrue(DayShowing(new DateTime(2024, 5, 31)).HasState(DatePickerDay.OUTSIDE));
            Assert.IsFalse(DayShowing(new DateTime(2024, 6, 1)).HasState(DatePickerDay.OUTSIDE),
                "the leading and trailing days are shown but dimmed, which is what keeps the "
                + "weeks whole without pretending they belong to this month");
        }

        [TestMethod]
        public void TheSelectedDayIsMarkedAndOnlyIt()
        {
            _picker.Value = JUNE;
            _picker.ShowMonth(JUNE);

            int marked = 0;

            foreach (DatePickerDay day in _picker.Days)
            {
                if (day.HasState(DatePickerDay.SELECTED))
                {
                    marked++;

                    Assert.AreEqual(JUNE, day.Date);
                }
            }

            Assert.AreEqual(1, marked);
        }

        [TestMethod]
        public void PagingMovesTheMonthWithoutTouchingTheValue()
        {
            _picker.Value = JUNE;
            _picker.ShowMonth(JUNE);

            _picker.StepMonth(1);

            Assert.AreEqual(new DateTime(2024, 7, 1), _picker.DisplayMonth);
            Assert.AreEqual(JUNE, _picker.Value, "looking is not choosing");
            Assert.AreEqual("July 2024", _picker.MonthTitle);
        }

        [TestMethod]
        public void ADayOutsideTheRangeIsDisabledAndRefusesToBePicked()
        {
            _picker.Minimum = new DateTime(2024, 6, 10);
            _picker.Maximum = new DateTime(2024, 6, 20);
            _picker.ShowMonth(JUNE);

            DatePickerDay early = DayShowing(new DateTime(2024, 6, 5));

            Assert.IsFalse(early.IsEnabled);

            early.PerformClick();

            Assert.IsNull(_picker.Value);
            Assert.AreEqual(0, _changed);

            _picker.Value = new DateTime(2024, 6, 25);

            Assert.IsNull(_picker.Value, "and the range holds against code too, not only clicks");
        }

        [TestMethod]
        public void OpeningShowsTheMonthOfTheValue()
        {
            _picker.Value = JUNE;
            _picker.StepMonth(-4);
            _picker.Open();

            Assert.IsTrue(_picker.IsOpen);
            Assert.AreEqual(new DateTime(2024, 6, 1), _picker.DisplayMonth,
                "wandering through the months and closing must not leave the calendar somewhere "
                + "else the next time it opens");
            Assert.IsTrue(_picker.HasState(DatePicker.OPEN));
        }

        [TestMethod]
        public void PickingADayClosesThePopup()
        {
            _picker.Open();
            _picker.ShowMonth(JUNE);
            DayShowing(JUNE).PerformClick();

            Assert.IsFalse(_picker.IsOpen);
            Assert.IsFalse(_picker.HasState(DatePicker.OPEN));
        }

        [TestMethod]
        public void ClickingTheBoxTogglesIt()
        {
            _picker.PerformClick();
            Assert.IsTrue(_picker.IsOpen);

            _picker.PerformClick();
            Assert.IsFalse(_picker.IsOpen);
        }

        [TestMethod]
        public void TheArrowsWalkTheCalendarOnlyWhileItIsOpen()
        {
            _surface.Focus(_picker);
            _picker.Value = JUNE;

            _surface.KeyDown(Key.Right, KeyModifiers.None);

            Assert.AreEqual(JUNE, _picker.Value,
                "a closed picker must leave the arrows to whatever is around it");

            _picker.Open();

            _surface.KeyDown(Key.Right, KeyModifiers.None);
            Assert.AreEqual(JUNE.AddDays(1), _picker.Value);

            _surface.KeyDown(Key.Down, KeyModifiers.None);
            Assert.AreEqual(JUNE.AddDays(8), _picker.Value, "Down is a week, not a day");

            _surface.KeyDown(Key.PageDown, KeyModifiers.None);
            Assert.AreEqual(JUNE.AddDays(8).AddMonths(1), _picker.Value);

            Assert.IsTrue(_picker.IsOpen, "and walking does not close it");
        }

        [TestMethod]
        public void EscapeClosesItAndSpaceOpensIt()
        {
            _surface.Focus(_picker);

            _surface.KeyDown(Key.Space, KeyModifiers.None);
            Assert.IsTrue(_picker.IsOpen);

            _surface.KeyDown(Key.Escape, KeyModifiers.None);
            Assert.IsFalse(_picker.IsOpen);
        }

        private VisualElement Title() => FindType(_picker.Popup, DatePicker.TITLE);

        private static VisualElement FindType(VisualElement element, string typeName)
        {
            if (element.TypeName == typeName)
            {
                return element;
            }

            foreach (VisualElement child in element.ChildElements)
            {
                VisualElement found = FindType(child, typeName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private string PickTexts() => string.Join(",", System.Linq.Enumerable.Select(_picker.Picks, p => p.Text ?? "_"));

        [TestMethod]
        public void TheTitleGoesUpToTheMonthsAndAMonthComesBackDownToItsDays()
        {
            _picker.Value = JUNE;
            _picker.Open();
            Layout();

            Title().PerformClick();
            Layout();

            Assert.AreEqual(DatePickerView.Months, _picker.View);
            Assert.AreEqual("2024", _picker.MonthTitle);
            Assert.AreEqual("Jan,Feb,Mar,Apr,May,Jun,Jul,Aug,Sep,Oct,Nov,Dec", PickTexts());
            Assert.IsTrue(_picker.Picks[5].HasState(DatePickerDay.SELECTED), "June holds the value");
            Assert.IsNotNull(FindType(_picker.Popup, DatePicker.PICKS), "the twelve cells are shown");
            Assert.IsNull(FindType(_picker.Popup, DatePicker.DAYS), "instead of the days");
            Assert.IsTrue(_picker.IsOpen, "and the popup stays open");

            _picker.Picks[1].PerformClick();
            Layout();

            Assert.AreEqual(DatePickerView.Days, _picker.View);
            Assert.AreEqual(new DateTime(2024, 2, 1), _picker.DisplayMonth);
            Assert.AreEqual(JUNE, _picker.Value, "looking at February is not choosing a day");
            Assert.IsTrue(_picker.IsOpen);
        }

        [TestMethod]
        public void TheYearsComeTwelveAtATimeAroundTheirDecade()
        {
            _picker.Value = JUNE;
            _picker.Open();

            Title().PerformClick();
            Title().PerformClick();
            Layout();

            Assert.AreEqual(DatePickerView.Years, _picker.View);
            Assert.AreEqual("2020 – 2029", _picker.MonthTitle);
            Assert.AreEqual("2019,2020,2021,2022,2023,2024,2025,2026,2027,2028,2029,2030", PickTexts());
            Assert.IsTrue(_picker.Picks[0].HasState(DatePickerDay.OUTSIDE));
            Assert.IsFalse(Title().IsEnabled, "there is nothing above the years");

            Title().PerformClick();
            Assert.AreEqual(DatePickerView.Years, _picker.View);

            FindType(_picker.Popup, DatePicker.NEXT).PerformClick();
            Assert.AreEqual("2030 – 2039", _picker.MonthTitle, "the arrows turn a decade here");

            _picker.Picks[8].PerformClick();

            Assert.AreEqual(DatePickerView.Months, _picker.View);
            Assert.AreEqual(new DateTime(2037, 6, 1), _picker.DisplayMonth, "the month is kept across years");

            FindType(_picker.Popup, DatePicker.PREVIOUS).PerformClick();
            Assert.AreEqual("2036", _picker.MonthTitle, "and a year at the months");
        }

        [TestMethod]
        public void MonthsAndYearsOutsideTheRangeCannotBeChosen()
        {
            _picker.Minimum = new DateTime(2024, 3, 15);
            _picker.Maximum = new DateTime(2026, 2, 10);
            _picker.ShowMonth(JUNE);
            _picker.Open();
            _picker.ShowMonth(JUNE);
            _picker.ShowView(DatePickerView.Months);

            Assert.IsFalse(_picker.Picks[1].IsEnabled, "February 2024 is wholly before the minimum");
            Assert.IsTrue(_picker.Picks[2].IsEnabled, "March 2024 holds the minimum");

            _picker.PickAt(1);
            Assert.AreEqual(DatePickerView.Months, _picker.View);

            _picker.ShowView(DatePickerView.Years);

            Assert.IsFalse(_picker.Picks[4].IsEnabled, "2023");
            Assert.IsTrue(_picker.Picks[7].IsEnabled, "2026");
            Assert.IsFalse(_picker.Picks[8].IsEnabled, "2027");
        }

        [TestMethod]
        public void AClickOnSomethingInertInTheCalendarDoesNotCloseIt()
        {
            _picker.Open();
            _picker.ShowView(DatePickerView.Years);
            Layout();

            FindType(_picker.Popup, DatePicker.PICKS).PerformClick();

            Assert.IsTrue(_picker.IsOpen);
        }

        [TestMethod]
        public void TheKeyboardClimbsAndWalksTheMonthsAndYears()
        {
            _surface.Focus(_picker);
            _picker.Value = JUNE;
            _picker.Open();

            _surface.KeyDown(Key.Up, KeyModifiers.Control);
            Assert.AreEqual(DatePickerView.Months, _picker.View);

            _surface.KeyDown(Key.Right, KeyModifiers.None);
            _surface.KeyDown(Key.Down, KeyModifiers.None);
            Assert.AreEqual(new DateTime(2024, 11, 1), _picker.DisplayMonth, "Right a month, Down a row of four");
            Assert.IsTrue(_picker.Picks[10].HasState(DatePicker.HIGHLIGHTED));
            Assert.AreEqual(JUNE, _picker.Value, "walking the months chooses nothing");

            _surface.KeyDown(Key.Up, KeyModifiers.Control);
            _surface.KeyDown(Key.Left, KeyModifiers.None);
            Assert.AreEqual(new DateTime(2023, 11, 1), _picker.DisplayMonth);

            _surface.KeyDown(Key.Enter, KeyModifiers.None);
            Assert.AreEqual(DatePickerView.Months, _picker.View);
            Assert.IsTrue(_picker.IsOpen, "Enter goes down a level, it does not close");

            _surface.KeyDown(Key.Enter, KeyModifiers.None);
            Assert.AreEqual(DatePickerView.Days, _picker.View);
            Assert.AreEqual("November 2023", _picker.MonthTitle);
        }

        [TestMethod]
        public void ShiftPageDownIsAYear()
        {
            _surface.Focus(_picker);
            _picker.Value = JUNE;
            _picker.Open();

            _surface.KeyDown(Key.PageDown, KeyModifiers.Shift);

            Assert.AreEqual(JUNE.AddYears(1), _picker.Value);
        }

        [TestMethod]
        public void OpeningAgainStartsAtTheDays()
        {
            _picker.Open();
            _picker.ShowView(DatePickerView.Years);
            _picker.Close();
            _picker.Open();

            Assert.AreEqual(DatePickerView.Days, _picker.View);
            Assert.IsNotNull(FindType(_picker.Popup, DatePicker.DAYS));
        }

        [TestMethod]
        public void TheThemeLaysTheTwelveOutFourByThree()
        {
            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();
            _surface.Styles = styles;

            _picker.Open();
            _picker.ShowView(DatePickerView.Months);
            Layout();

            VisualElement first = _picker.Picks[0];

            for (int i = 1; i < DatePicker.PICK_COUNT; i++)
            {
                VisualElement pick = _picker.Picks[i];
                bool sameRow = i % DatePicker.PICKS_PER_ROW != 0;
                VisualElement previous = _picker.Picks[i - 1];

                Assert.AreEqual(first.ActualWidth, pick.ActualWidth, 0.5f, "every cell is as wide");

                if (sameRow)
                {
                    Assert.AreEqual(previous.Y, pick.Y, 0.5f, $"cell {i} is on the row of cell {i - 1}");
                    Assert.IsTrue(pick.X > previous.X, $"cell {i} is right of cell {i - 1}");
                }
                else
                {
                    Assert.IsTrue(pick.Y >= previous.Y + previous.ActualHeight - 0.5f, $"cell {i} starts a new row");
                }
            }

            Assert.IsTrue(first.ActualWidth * DatePicker.PICKS_PER_ROW > 180, "the four fill the calendar's width");
        }

        [TestMethod]
        public void ADisabledPickerDoesNotOpen()
        {
            _picker.Enabled = false;

            _picker.PerformClick();

            Assert.IsFalse(_picker.IsOpen);

            _picker.Open();

            Assert.IsFalse(_picker.IsOpen,
                "and not through the API either - a control that is off must be off however it "
                + "is reached");
        }
    }
}
