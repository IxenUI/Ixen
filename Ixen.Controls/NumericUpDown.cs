using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Shapes;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Globalization;

namespace Ixen.Controls
{
    public class NumericUpDown : VisualElement, IAccessibleRange
    {
        public const string FIELD = "NumericUpDownField";
        public const string INCREASE = "NumericUpDownIncrease";
        public const string DECREASE = "NumericUpDownDecrease";
        public const string MARK = "NumericUpDownMark";
        public const string EDITING = "editing";

        public const int REPEAT_DELAY = 400;
        public const int REPEAT_RATE = 50;

        public event EventHandler<EventArgs> ValueChanged;

        private readonly TextField _field;
        private readonly VisualElement _increase;
        private readonly VisualElement _decrease;

        private double _value;
        private double _minimum = double.MinValue;
        private double _maximum = double.MaxValue;
        private double _step = 1;
        private int _decimals;

        private IDisposable _repeat;
        private VisualElement _repeating;
        private VisualElement _pressedButton;

        public NumericUpDown()
        {
            TypeName = nameof(NumericUpDown);
            Role = AccessibleRole.Group;

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };

            _field = new TextField { TypeName = FIELD };
            _field.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };

            _increase = Button(INCREASE, "Increase", Marks.UP);
            _decrease = Button(DECREASE, "Decrease", Marks.DOWN);

            AddChildren(_field, _increase, _decrease);

            ShowValue();

            _field.GotFocus += OnFieldGotFocus;
            _field.LostFocus += OnFieldLostFocus;
            KeyDown += OnKeyDown;
            PointerWheel += OnWheel;
        }

        private VisualElement Button(string typeName, string label, string mark)
        {
            var button = new VisualElement
            {
                TypeName = typeName,
                Role = AccessibleRole.Button,
                Label = label,
                FocusOnPress = false
            };

            button.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };
            button.Styles.ContentAlign = new ContentAlignStyleDescriptor
            {
                Horizontal = ContentAlign.Center,
                Vertical = ContentVAlign.Middle
            };

            var shape = new Path { TypeName = MARK, Data = mark, Role = AccessibleRole.Presentation };

            shape.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            shape.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };

            button.AddChild(shape);

            button.PointerDown += OnButtonDown;
            button.PointerUp += OnButtonUp;
            button.PointerClick += OnButtonClick;

            return button;
        }

        public TextField Field => _field;

        public VisualElement IncreaseButton => _increase;

        public VisualElement DecreaseButton => _decrease;

        public string Placeholder
        {
            get => _field.Placeholder;
            set => _field.Placeholder = value;
        }

        public string IncreaseLabel
        {
            get => _increase.Label;
            set => _increase.Label = value;
        }

        public string DecreaseLabel
        {
            get => _decrease.Label;
            set => _decrease.Label = value;
        }

        public double Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;

                Set(_value, false);
            }
        }

        public double Maximum
        {
            get => _maximum;
            set
            {
                _maximum = value;

                Set(_value, false);
            }
        }

        public double Step
        {
            get => _step;
            set => _step = value < 0 ? 0 : value;
        }

        public int Decimals
        {
            get => _decimals;
            set
            {
                int decimals = value < 0 ? 0 : (value > 15 ? 15 : value);

                if (decimals == _decimals)
                {
                    return;
                }

                _decimals = decimals;

                Set(_value, false);
                ShowValue();
            }
        }

        public double Value
        {
            get => _value;
            set => Set(value, false);
        }

        public bool IsEditing => Host != null && Host.FocusedElement == _field;

        public string Format(double value) => value.ToString("F" + _decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);

        public void StepUp() => StepBy(1);

        public void StepDown() => StepBy(-1);

        private void StepBy(double steps)
        {
            if (!IsEnabled)
            {
                return;
            }

            Commit();
            Set(_value + (steps * _step), true);
        }

        private void Set(double value, bool interactive)
        {
            double clamped = Clamp(Round(value));

            if (clamped.Equals(_value))
            {
                if (interactive)
                {
                    ShowValue();
                }

                return;
            }

            _value = clamped;

            AccessibleValue = Format(_value);

            ShowValue();

            if (interactive)
            {
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private double Round(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return _value;
            }

            return Math.Round(value, _decimals, MidpointRounding.AwayFromZero);
        }

        private double Clamp(double value)
        {
            if (value < _minimum)
            {
                return _minimum;
            }

            return value > _maximum ? _maximum : value;
        }

        private void ShowValue() => _field.Text = Format(_value);

        private bool TryRead(out double value)
        {
            string text = _field.Text == null ? string.Empty : _field.Text.Trim();

            return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
                || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private void Commit()
        {
            if (string.Equals(_field.Text, Format(_value), StringComparison.Ordinal))
            {
                return;
            }

            if (TryRead(out double typed))
            {
                Set(typed, true);
            }
            else
            {
                ShowValue();
            }
        }

        private void OnFieldGotFocus(object sender, EventArgs args) => ToggleState(EDITING, true);

        private void OnFieldLostFocus(object sender, EventArgs args)
        {
            ToggleState(EDITING, false);

            Host?.Post(CommitUnlessEditing);
        }

        private void CommitUnlessEditing()
        {
            if (!IsEditing)
            {
                Commit();
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Modifiers != KeyModifiers.None)
            {
                return;
            }

            switch (args.Key)
            {
                case Key.Up:
                    args.Handled = true;
                    StepBy(1);
                    break;

                case Key.Down:
                    args.Handled = true;
                    StepBy(-1);
                    break;

                case Key.PageUp:
                    args.Handled = true;
                    StepBy(10);
                    break;

                case Key.PageDown:
                    args.Handled = true;
                    StepBy(-10);
                    break;

                case Key.Enter:
                    Commit();
                    break;

                case Key.Escape:
                    if (string.Equals(_field.Text, Format(_value), StringComparison.Ordinal))
                    {
                        return;
                    }

                    args.Handled = true;
                    ShowValue();
                    _field.SelectAll();
                    break;
            }
        }

        private void OnWheel(object sender, WheelEventArgs args)
        {
            if (!IsEditing || args.DeltaY == 0)
            {
                return;
            }

            args.Handled = true;

            StepBy(args.DeltaY > 0 ? 1 : -1);
        }

        private void OnButtonDown(object sender, PointerEventArgs args)
        {
            if (args.Button != PointerButton.Left)
            {
                return;
            }

            var button = (VisualElement)sender;

            args.Handled = true;

            _pressedButton = button;

            Press(button);

            StopRepeat();

            if (Host?.Scheduler != null)
            {
                _repeating = button;
                _repeat = Host.Scheduler.Schedule(REPEAT_DELAY, false, BeginRepeat);
            }
        }

        private void OnButtonUp(object sender, PointerEventArgs args)
        {
            StopRepeat();

            Host?.Post(ForgetPress);
        }

        private void ForgetPress() => _pressedButton = null;

        private void OnButtonClick(object sender, PointerEventArgs args)
        {
            args.Handled = true;

            if (_pressedButton == sender)
            {
                _pressedButton = null;
                return;
            }

            Press((VisualElement)sender);
        }

        private void Press(VisualElement button) => StepBy(button == _increase ? 1 : -1);

        private void BeginRepeat()
        {
            _repeat = Host?.Scheduler?.Schedule(REPEAT_RATE, true, Repeat);
        }

        private void Repeat()
        {
            if (_repeating == null || Host == null || !Within(Host.PressedElement, _repeating))
            {
                StopRepeat();
                return;
            }

            Press(_repeating);
        }

        private static bool Within(VisualElement element, VisualElement ancestor)
        {
            for (VisualElement step = element; step != null; step = step.Parent)
            {
                if (step == ancestor)
                {
                    return true;
                }
            }

            return false;
        }

        private void StopRepeat()
        {
            _repeat?.Dispose();
            _repeat = null;
            _repeating = null;
        }

        protected override void OnHostChanged()
        {
            base.OnHostChanged();

            if (Host == null)
            {
                StopRepeat();
                _pressedButton = null;
            }
        }

        bool IAccessibleRange.HasRange => true;

        float IAccessibleRange.Minimum => ToFloat(_minimum);

        float IAccessibleRange.Maximum => ToFloat(_maximum);

        float IAccessibleRange.Value => ToFloat(_value);

        float IAccessibleRange.Step => ToFloat(_step);

        bool IAccessibleRange.CanSetValue => IsEnabled;

        void IAccessibleRange.SetValue(float value)
        {
            if (!IsEnabled)
            {
                return;
            }

            Set(value, true);
        }

        private static float ToFloat(double value)
        {
            if (value <= float.MinValue)
            {
                return float.MinValue;
            }

            return value >= float.MaxValue ? float.MaxValue : (float)value;
        }
    }
}
