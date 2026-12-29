using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Shapes;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Collections.Generic;

namespace Ixen.Controls
{
    public class ComboBox : VisualElement, IExpandable
    {
        public const string LABEL = "ComboBoxLabel";
        public const string CHEVRON = "ComboBoxChevron";
        public const string OPEN = "open";


        public event EventHandler<EventArgs> SelectedIndexChanged;

        private readonly VisualElement _label;
        private readonly Menu _menu;

        private string _placeholder;
        private int _selected = -1;
        private bool _interacting;

        public ComboBox()
        {
            TypeName = nameof(ComboBox);
            Focusable = true;
            Role = AccessibleRole.ComboBox;

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };

            var label = Part(LABEL);
            var chevron = Shape(CHEVRON);

            chevron.Role = AccessibleRole.Presentation;

            var menu = new Menu();

            AddChildren(label, chevron, menu);

            _label = label;
            _menu = menu;
            _menu.AnchorElement = this;
            _menu.ItemInvoked += OnItemInvoked;
            _menu.Closed += OnMenuClosed;

            PointerClick += OnPointerClick;
            KeyDown += OnKeyDown;
        }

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

        protected override VisualElement ContentHost => (VisualElement)_menu ?? this;

        protected override void OnHostChanged()
        {
            base.OnHostChanged();

            if (Host != null)
            {
                Refresh();
            }
        }

        public Menu Menu => _menu;

        public bool IsOpen => _menu.Open;

        public string Placeholder
        {
            get => _placeholder;
            set
            {
                _placeholder = value;

                Refresh();
            }
        }

        public int SelectedIndex
        {
            get => _selected;
            set => Select(value);
        }

        public MenuItem SelectedItem
        {
            get
            {
                List<MenuItem> items = Items();

                return _selected >= 0 && _selected < items.Count ? items[_selected] : null;
            }
        }

        public string SelectedText => SelectedItem?.Text;

        public string DisplayText => _label.Text;

        public void Open()
        {
            if (!IsEnabled || _menu.Open)
            {
                return;
            }

            _menu.Panel.Styles.MinWidth = new MinWidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = ActualWidth };
            _menu.Panel.Invalidate();
            _menu.Open = true;

            AddState(OPEN);

            (SelectedItem ?? First())?.Focus();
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

        private List<MenuItem> Items() => new(_menu.Items);

        private MenuItem First()
        {
            foreach (MenuItem item in _menu.Items)
            {
                return item;
            }

            return null;
        }

        private void Select(int index)
        {
            int count = Items().Count;

            int clamped = index < 0 || (count > 0 && index >= count) ? -1 : index;

            if (_selected == clamped)
            {
                return;
            }

            _selected = clamped;

            Refresh();

            if (_interacting)
            {
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Refresh()
        {
            _label.Text = SelectedText ?? _placeholder ?? string.Empty;
        }

        private void Step(int direction)
        {
            List<MenuItem> items = Items();

            if (items.Count == 0)
            {
                return;
            }

            int next = _selected < 0
                ? (direction > 0 ? 0 : items.Count - 1)
                : (_selected + direction + items.Count) % items.Count;

            Interact(() => Select(next));
        }

        private void Interact(Action action)
        {
            _interacting = true;

            try
            {
                action();
            }
            finally
            {
                _interacting = false;
            }
        }

        private void OnItemInvoked(object sender, MenuItemEventArgs args)
        {
            Interact(() => Select(Items().IndexOf(args.Item)));

            Focus();
        }

        private void OnMenuClosed(object sender, EventArgs args)
        {
            RemoveState(OPEN);
        }

        private void OnPointerClick(object sender, PointerEventArgs args)
        {
            if (args.Source is MenuItem || !IsEnabled)
            {
                return;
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

            switch (args.Key)
            {
                case Key.Enter:
                case Key.Space:
                    args.Handled = true;
                    Toggle();
                    break;

                case Key.Down:
                case Key.Up:
                    if (Host != null && Host.SpatialNavigation)
                    {
                        break;
                    }

                    args.Handled = true;
                    Step(args.Key == Key.Down ? 1 : -1);
                    break;

                case Key.Escape:
                    if (_menu.Open)
                    {
                        args.Handled = true;
                        Close();
                    }

                    break;
            }
        }
    }
}
