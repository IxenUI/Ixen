using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Shapes;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ixen.Controls
{
    public class DatePicker : VisualElement, IExpandable
    {
        public const string LABEL = "DatePickerLabel";
        public const string CHEVRON = "DatePickerChevron";
        public const string CALENDAR = "DatePickerCalendar";
        public const string NAV = "DatePickerNav";
        public const string TITLE = "DatePickerTitle";
        public const string PREVIOUS = "DatePickerPrevious";
        public const string NEXT = "DatePickerNext";
        public const string WEEK = "DatePickerWeek";
        public const string WEEKDAY = "DatePickerWeekday";
        public const string DAYS = "DatePickerDays";
        public const string PICKS = "DatePickerPicks";
        public const string PICK = "DatePickerPick";
        public const string OPEN = "open";
        public const string HIGHLIGHTED = "highlighted";

        public const int WEEKS = 6;
        public const int DAYS_IN_WEEK = 7;
        public const int PICK_COUNT = 12;
        public const int PICKS_PER_ROW = 4;

        private const int MONTHS_IN_YEAR = 12;
        private const int YEARS_IN_DECADE = 10;

        private const string DEFAULT_FORMAT = "d";

        public event EventHandler<EventArgs> ValueChanged;

        private readonly VisualElement _label;
        private VisualElement _title;
        private VisualElement _calendar;
        private VisualElement _week;
        private VisualElement _dayGrid;
        private VisualElement _pickGrid;
        private readonly List<VisualElement> _weekdays = new();
        private readonly List<DatePickerDay> _days = new();
        private readonly List<VisualElement> _picks = new();
        private readonly DateTime[] _pickDates = new DateTime[PICK_COUNT];
        private readonly Menu _menu;
        private DatePickerView _view = DatePickerView.Days;

        private CultureInfo _culture = CultureInfo.CurrentCulture;
        private DateTime _month = Today();
        private DateTime? _value;
        private DateTime? _minimum;
        private DateTime? _maximum;
        private string _placeholder;
        private string _format = DEFAULT_FORMAT;
        private bool _interacting;

        public DatePicker()
        {
            TypeName = nameof(DatePicker);
            Focusable = true;
            Role = AccessibleRole.ComboBox;

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };

            _label = Part(LABEL);

            VisualElement chevron = Shape(CHEVRON);

            chevron.Role = AccessibleRole.Presentation;

            _menu = new Menu { AnchorElement = this };
            _menu.Closed += OnMenuClosed;

            AddChildren(_label, chevron, _menu);

            BuildCalendar();

            PointerClick += OnPointerClick;
            KeyDown += OnKeyDown;

            Refresh();
        }

        public Menu Popup => _menu;

        public bool IsOpen => _menu.Open;

        public IReadOnlyList<DatePickerDay> Days => _days;

        public string DisplayText => _label.Text;

        public string MonthTitle => _title.Text;

        public DateTime DisplayMonth => _month;

        public IReadOnlyList<VisualElement> Picks => _picks;

        public DatePickerView View
        {
            get => _view;
            set => ShowView(value);
        }

        public void ShowView(DatePickerView view)
        {
            _view = view;

            bool days = view == DatePickerView.Days;

            if (days && _pickGrid.Parent != null)
            {
                _calendar.RemoveChild(_pickGrid);
                _calendar.AddChildren(_week, _dayGrid);
            }
            else if (!days && _pickGrid.Parent == null)
            {
                _calendar.RemoveChild(_week);
                _calendar.RemoveChild(_dayGrid);
                _calendar.AddChild(_pickGrid);
            }

            Rebuild();
        }

        public void ZoomOut()
        {
            if (_view != DatePickerView.Years)
            {
                ShowView(_view + 1);
            }
        }

        public void PickAt(int index)
        {
            if (index < 0 || index >= PICK_COUNT || _view == DatePickerView.Days || !_picks[index].IsEnabled)
            {
                return;
            }

            DateTime date = _pickDates[index];

            if (_view == DatePickerView.Months)
            {
                _month = date;
                ShowView(DatePickerView.Days);
            }
            else
            {
                _month = new DateTime(date.Year, _month.Month, 1);
                ShowView(DatePickerView.Months);
            }
        }

        public CultureInfo Culture
        {
            get => _culture;
            set
            {
                _culture = value ?? CultureInfo.CurrentCulture;

                Rebuild();
                Refresh();
            }
        }

        public string Format
        {
            get => _format;
            set
            {
                _format = string.IsNullOrEmpty(value) ? DEFAULT_FORMAT : value;

                Refresh();
            }
        }

        public string Placeholder
        {
            get => _placeholder;
            set
            {
                _placeholder = value;

                Refresh();
            }
        }

        public DateTime? Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;

                Rebuild();
            }
        }

        public DateTime? Maximum
        {
            get => _maximum;
            set
            {
                _maximum = value;

                Rebuild();
            }
        }

        public DateTime? Value
        {
            get => _value;
            set => Set(value);
        }

        public void Open()
        {
            if (!IsEnabled || _menu.Open)
            {
                return;
            }

            _month = Month(_value ?? Today());

            ShowView(DatePickerView.Days);

            _menu.Open = true;

            AddState(OPEN);
        }

        public void Close() => _menu.Close();

        bool IExpandable.CanExpand => true;

        bool IExpandable.IsExpanded => IsOpen;

        void IExpandable.SetExpanded(bool expanded)
        {
            if (expanded)
            {
                Open();
            }
            else
            {
                Close();
            }
        }

        public void Toggle()
        {
            if (_menu.Open)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void ShowMonth(DateTime month)
        {
            _month = Month(month);

            Rebuild();
        }

        public void StepMonth(int months) => ShowMonth(Shifted(_month, months));

        private static DateTime Shifted(DateTime month, int months)
        {
            int index = month.Year * MONTHS_IN_YEAR + month.Month - 1 + months;
            int lowest = DateTime.MinValue.Year * MONTHS_IN_YEAR;
            int highest = DateTime.MaxValue.Year * MONTHS_IN_YEAR + MONTHS_IN_YEAR - 1;

            index = Math.Max(lowest, Math.Min(highest, index));

            return new DateTime(index / MONTHS_IN_YEAR, index % MONTHS_IN_YEAR + 1, 1);
        }

        private int StepOfView()
        {
            switch (_view)
            {
                case DatePickerView.Months:
                    return MONTHS_IN_YEAR;
                case DatePickerView.Years:
                    return MONTHS_IN_YEAR * YEARS_IN_DECADE;
                default:
                    return 1;
            }
        }

        public bool CanSelect(DateTime date)
        {
            DateTime day = date.Date;

            return (!_minimum.HasValue || day >= _minimum.Value.Date)
                && (!_maximum.HasValue || day <= _maximum.Value.Date);
        }

        private static DateTime Today() => DateTime.Now.Date;

        private static DateTime Month(DateTime date) => new DateTime(date.Year, date.Month, 1);

        private static Path Shape(string typeName)
        {
            var shape = new Path { TypeName = typeName, Data = Marks.DOWN };

            shape.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            shape.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };

            return shape;
        }

        private static VisualElement Part(string typeName)
        {
            var part = new VisualElement { TypeName = typeName };

            part.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            part.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };

            return part;
        }

        private void BuildCalendar()
        {
            var calendar = new VisualElement { TypeName = CALENDAR };

            calendar.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            var nav = new VisualElement { TypeName = NAV };

            nav.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };

            var previous = new Path
            {
                TypeName = PREVIOUS,
                Data = Marks.DOWN,
                Focusable = true,
                Role = AccessibleRole.Button
            };

            var next = new Path
            {
                TypeName = NEXT,
                Data = Marks.DOWN,
                Focusable = true,
                Role = AccessibleRole.Button
            };

            previous.PointerClick += (sender, args) => Step(args, -1);
            next.PointerClick += (sender, args) => Step(args, 1);

            var title = new VisualElement { TypeName = TITLE, Role = AccessibleRole.Button };

            title.PointerClick += OnTitleClick;

            nav.AddChildren(previous, title, next);

            var week = new VisualElement { TypeName = WEEK };

            week.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };

            for (int i = 0; i < DAYS_IN_WEEK; i++)
            {
                var weekday = new VisualElement
                {
                    TypeName = WEEKDAY,
                    Role = AccessibleRole.Presentation
                };

                _weekdays.Add(weekday);
                week.AddChild(weekday);
            }

            var days = new VisualElement { TypeName = DAYS };

            days.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Grid };

            for (int i = 0; i < WEEKS * DAYS_IN_WEEK; i++)
            {
                var day = new DatePickerDay();

                day.PointerClick += OnDayClick;

                _days.Add(day);
                days.AddChild(day);
            }

            var picks = new VisualElement { TypeName = PICKS };

            picks.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Grid };

            for (int i = 0; i < PICK_COUNT; i++)
            {
                var pick = new VisualElement { TypeName = PICK, Role = AccessibleRole.Button };

                pick.PointerClick += OnPickClick;

                _picks.Add(pick);
                picks.AddChild(pick);
            }

            calendar.AddChildren(nav, week, days);

            _menu.AddChild(calendar);

            _title = title;
            _calendar = calendar;
            _week = week;
            _dayGrid = days;
            _pickGrid = picks;

            Rebuild();
        }

        private void Rebuild()
        {
            if (_title == null)
            {
                return;
            }

            DateTimeFormatInfo info = _culture.DateTimeFormat;

            int decade = _month.Year - _month.Year % YEARS_IN_DECADE;

            switch (_view)
            {
                case DatePickerView.Months:
                    _title.Text = _month.Year.ToString(_culture);
                    break;
                case DatePickerView.Years:
                    _title.Text = decade.ToString(_culture) + " – " + (decade + YEARS_IN_DECADE - 1).ToString(_culture);
                    break;
                default:
                    _title.Text = _month.ToString("MMMM yyyy", _culture);
                    break;
            }

            _title.Enabled = _view != DatePickerView.Years;

            RebuildPicks(decade);

            for (int i = 0; i < _weekdays.Count; i++)
            {
                int index = ((int)info.FirstDayOfWeek + i) % DAYS_IN_WEEK;

                _weekdays[i].Text = info.AbbreviatedDayNames[index];
            }

            DateTime first = Month(_month);
            int offset = ((int)first.DayOfWeek - (int)info.FirstDayOfWeek + DAYS_IN_WEEK)
                % DAYS_IN_WEEK;
            DateTime start = first.AddDays(-offset);
            DateTime today = Today();

            for (int i = 0; i < _days.Count; i++)
            {
                DateTime date = start.AddDays(i);

                _days[i].Set(
                    date,
                    _culture,
                    date.Month == _month.Month && date.Year == _month.Year,
                    date == today,
                    _value.HasValue && _value.Value.Date == date,
                    CanSelect(date));
            }
        }

        private void RebuildPicks(int decade)
        {
            DateTime today = Today();

            for (int i = 0; i < PICK_COUNT; i++)
            {
                VisualElement pick = _picks[i];
                bool months = _view != DatePickerView.Years;
                int year = months ? _month.Year : decade - 1 + i;

                if (year < DateTime.MinValue.Year || year > DateTime.MaxValue.Year)
                {
                    _pickDates[i] = DateTime.MinValue;
                    pick.Text = null;
                    pick.Label = null;
                    pick.ToggleState(DatePickerDay.SELECTED, false);
                    pick.ToggleState(DatePickerDay.TODAY, false);
                    pick.ToggleState(DatePickerDay.OUTSIDE, true);
                    pick.ToggleState(HIGHLIGHTED, false);
                    pick.Enabled = false;
                    continue;
                }

                DateTime first = months ? new DateTime(year, i + 1, 1) : new DateTime(year, 1, 1);
                DateTime last = months
                    ? new DateTime(year, i + 1, DateTime.DaysInMonth(year, i + 1))
                    : new DateTime(year, 12, 31);

                _pickDates[i] = first;

                pick.Text = months
                    ? _culture.DateTimeFormat.AbbreviatedMonthNames[i]
                    : year.ToString(_culture);
                pick.Label = months ? first.ToString("MMMM yyyy", _culture) : pick.Text;

                pick.ToggleState(DatePickerDay.SELECTED,
                    _value.HasValue && _value.Value >= first && _value.Value <= last);
                pick.ToggleState(DatePickerDay.TODAY, today >= first && today <= last);
                pick.ToggleState(DatePickerDay.OUTSIDE, !months && (i == 0 || i == PICK_COUNT - 1));
                pick.ToggleState(HIGHLIGHTED, months ? i + 1 == _month.Month : year == _month.Year);

                pick.Enabled = (!_minimum.HasValue || last >= _minimum.Value.Date)
                    && (!_maximum.HasValue || first <= _maximum.Value.Date);
            }
        }

        private void Refresh()
        {
            _label.Text = _value.HasValue
                ? _value.Value.ToString(_format, _culture)
                : _placeholder ?? string.Empty;
        }

        private void Set(DateTime? value)
        {
            DateTime? clamped = value.HasValue ? value.Value.Date : (DateTime?)null;

            if (clamped.HasValue && !CanSelect(clamped.Value))
            {
                return;
            }

            if (Nullable.Equals(clamped, _value))
            {
                return;
            }

            _value = clamped;

            if (clamped.HasValue)
            {
                _month = Month(clamped.Value);
            }

            Rebuild();
            Refresh();

            if (_interacting)
            {
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Pick(DateTime date, bool close)
        {
            _interacting = true;

            try
            {
                Set(date);
            }
            finally
            {
                _interacting = false;
            }

            if (close)
            {
                Close();
                Focus();
            }
        }

        private void Step(PointerEventArgs args, int months)
        {
            args.Handled = true;

            StepMonth(months * StepOfView());
        }

        private void OnTitleClick(object sender, PointerEventArgs args)
        {
            args.Handled = true;

            ZoomOut();
        }

        private void OnPickClick(object sender, PointerEventArgs args)
        {
            args.Handled = true;

            PickAt(_picks.IndexOf(sender as VisualElement));
        }

        private void OnDayClick(object sender, PointerEventArgs args)
        {
            var day = sender as DatePickerDay;

            if (day == null || !day.IsEnabled)
            {
                return;
            }

            args.Handled = true;

            Pick(day.Date, true);
        }

        private void OnMenuClosed(object sender, EventArgs args) => RemoveState(OPEN);

        private void OnPointerClick(object sender, PointerEventArgs args)
        {
            if (args.Source is DatePickerDay || !IsEnabled)
            {
                return;
            }

            for (VisualElement element = args.Source; element != null && element != this; element = element.Parent)
            {
                if (element == _menu)
                {
                    args.Handled = true;
                    return;
                }
            }

            args.Handled = true;

            Toggle();
        }

        private void OnKeyDown(object sender, KeyEventArgs args)
        {
            if (!IsEnabled)
            {
                return;
            }

            if (_menu.Open && args.Key == Key.Up && args.Modifiers == KeyModifiers.Control)
            {
                args.Handled = true;
                ZoomOut();
                return;
            }

            if (_menu.Open && _view != DatePickerView.Days && OnPickKey(args))
            {
                args.Handled = true;
                return;
            }

            switch (args.Key)
            {
                case Key.Enter:
                case Key.Space:
                    args.Handled = true;
                    Toggle();
                    break;

                case Key.Escape:
                    if (_menu.Open)
                    {
                        args.Handled = true;
                        Close();
                        Focus();
                    }

                    break;

                case Key.Left:
                    Move(args, -1);
                    break;

                case Key.Right:
                    Move(args, 1);
                    break;

                case Key.Up:
                    Move(args, -DAYS_IN_WEEK);
                    break;

                case Key.Down:
                    Move(args, DAYS_IN_WEEK);
                    break;

                case Key.PageUp:
                    Jump(args, args.Modifiers == KeyModifiers.Shift ? -MONTHS_IN_YEAR : -1);
                    break;

                case Key.PageDown:
                    Jump(args, args.Modifiers == KeyModifiers.Shift ? MONTHS_IN_YEAR : 1);
                    break;
            }
        }

        private bool OnPickKey(KeyEventArgs args)
        {
            int unit = _view == DatePickerView.Months ? 1 : MONTHS_IN_YEAR;

            switch (args.Key)
            {
                case Key.Left:
                    StepMonth(-unit);
                    return true;

                case Key.Right:
                    StepMonth(unit);
                    return true;

                case Key.Up:
                    StepMonth(-unit * PICKS_PER_ROW);
                    return true;

                case Key.Down:
                    StepMonth(unit * PICKS_PER_ROW);
                    return true;

                case Key.PageUp:
                    StepMonth(-StepOfView());
                    return true;

                case Key.PageDown:
                    StepMonth(StepOfView());
                    return true;

                case Key.Enter:
                case Key.Space:
                    PickAt(HighlightedPick());
                    return true;

                default:
                    return false;
            }
        }

        private int HighlightedPick()
        {
            for (int i = 0; i < PICK_COUNT; i++)
            {
                if (_picks[i].HasState(HIGHLIGHTED))
                {
                    return i;
                }
            }

            return -1;
        }

        private void Move(KeyEventArgs args, int days)
        {
            if (!_menu.Open)
            {
                return;
            }

            args.Handled = true;

            Pick((_value ?? Today()).AddDays(days), false);
        }

        private void Jump(KeyEventArgs args, int months)
        {
            if (!_menu.Open)
            {
                return;
            }

            args.Handled = true;

            Pick((_value ?? Today()).AddMonths(months), false);
        }
    }
}
