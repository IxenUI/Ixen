using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Collections.Generic;

namespace Ixen.Controls
{
    public class Menu : VisualElement, IMenuOwner
    {
        public const string PANEL = "MenuPanel";

        public event EventHandler<MenuItemEventArgs> ItemInvoked;
        public event EventHandler<EventArgs> Closed;
        public event EventHandler<EventArgs> OpenChanged;

        private readonly VisualElement _panel;

        private bool _open;
        private bool _interacting;
        private VisualElement _watched;

        public Menu()
        {
            TypeName = nameof(Menu);
            Role = AccessibleRole.Menu;
            ShortcutsWhenHidden = true;

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Fixed };
            Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };

            var panel = new VisualElement { TypeName = PANEL };

            panel.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            panel.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            panel.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };
            panel.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            panel.Styles.Top = new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };

            AddChild(panel);

            _panel = panel;

            Apply();

            KeyDown += OnKeyDown;
            TextInput += OnTypeAhead;
        }

        private readonly TypeAhead _typeAhead = new TypeAhead();

        internal bool ContinuesSearch(KeyEventArgs args) => _typeAhead.Continues(args);

        private List<MenuItem> Reachable()
        {
            var items = new List<MenuItem>();

            foreach (MenuItem item in Items)
            {
                if (item.IsEnabled && item.Styles.Visibility?.Value != Visibility.Hidden)
                {
                    items.Add(item);
                }
            }

            return items;
        }

        private void OnTypeAhead(object sender, TextInputEventArgs args)
        {
            if (args.Handled)
            {
                return;
            }

            List<MenuItem> items = Reachable();
            int from = items.FindIndex(i => i.Host != null && i.Host.FocusedElement == i);
            int to = _typeAhead.Next(args.Text, from, items.Count, index => items[index].Text, Host?.Scheduler);

            if (to < 0)
            {
                return;
            }

            args.Handled = true;

            if (to != from)
            {
                items[to].Focus();
            }
        }

        protected override VisualElement ContentHost => _panel ?? this;

        public VisualElement Panel => _panel;

        public bool Open
        {
            get => _open;
            set
            {
                if (_open == value)
                {
                    return;
                }

                _open = value;

                Apply();
                Watch();

                if (!_open)
                {
                    CloseSubmenus(null);

                    Closed?.Invoke(this, EventArgs.Empty);
                }

                if (_interacting)
                {
                    OpenChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        internal void RaiseItemInvoked(MenuItem item)
        {
            ItemInvoked?.Invoke(this, new MenuItemEventArgs(item));
        }

        public void CloseChain()
        {
            VisualElement anchor = AnchorElement;

            Close();

            if (!(anchor is MenuItem item))
            {
                return;
            }

            for (VisualElement element = item.Parent; element != null; element = element.Parent)
            {
                if (element is Menu menu)
                {
                    menu.CloseChain();

                    return;
                }

                if (element is IMenuOwner owner)
                {
                    owner.Changed();

                    return;
                }
            }
        }

        bool IMenuOwner.IsVertical => true;

        bool IMenuOwner.HoverOpens => true;

        void IMenuOwner.ItemActivated(MenuItem item)
        {
            RaiseItemInvoked(item);
            CloseChain();
        }

        void IMenuOwner.CloseSubmenus(MenuItem except) => CloseSubmenus(except);

        void IMenuOwner.Changed()
        {
        }

        internal void CloseSubmenus(MenuItem except)
        {
            foreach (MenuItem item in Items)
            {
                if (item != except)
                {
                    item.CloseSubmenu();
                }
            }
        }

        public void FocusFirst()
        {
            foreach (MenuItem item in Items)
            {
                item.Focus();

                return;
            }
        }

        public void OpenAt(float x, float y)
        {
            Styles.AnchorPlacement = new AnchorPlacementStyleDescriptor
            {
                Side = AnchorSide.Below,
                Align = AnchorAlign.Start
            };

            AnchorAt(x, y);
            Invalidate();

            Open = true;
        }

        public void Close()
        {
            _interacting = true;

            try
            {
                Open = false;
            }
            finally
            {
                _interacting = false;
            }
        }

        public IEnumerable<MenuItem> Items
        {
            get
            {
                foreach (VisualElement child in _panel.ChildElements)
                {
                    if (child is MenuItem item)
                    {
                        yield return item;
                    }
                }
            }
        }

        private void Apply()
        {
            Styles.Visibility = new VisibilityStyleDescriptor
            {
                Value = _open ? Visibility.Visible : Visibility.Hidden
            };

            Invalidate();
        }

        private void Watch()
        {
            if (_watched != null)
            {
                _watched.PointerDown -= OnRootPointerDown;
                _watched.KeyDown -= OnRootKeyDown;
                _watched = null;
            }

            if (!_open)
            {
                return;
            }

            VisualElement root = this;

            while (root.Parent != null)
            {
                root = root.Parent;
            }

            _watched = root;
            _watched.PointerDown += OnRootPointerDown;
            _watched.KeyDown += OnRootKeyDown;
        }

        private void OnRootKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Handled || args.Key != Key.Escape || args.Modifiers != KeyModifiers.None)
            {
                return;
            }

            args.Handled = true;
            Close();
        }

        private void OnRootPointerDown(object sender, PointerEventArgs args)
        {
            for (VisualElement element = args.Source; element != null; element = element.Parent)
            {
                if (element == this || element == AnchorElement)
                {
                    return;
                }
            }

            Close();
        }

        private void OnKeyDown(object sender, KeyEventArgs args)
        {
            if (_typeAhead.Continues(args))
            {
                args.Handled = true;
                return;
            }

            switch (args.Key)
            {
                case Key.Escape:
                    args.Handled = true;
                    Close();
                    break;

                case Key.Down:
                    args.Handled = true;
                    Step(1);
                    break;

                case Key.Up:
                    args.Handled = true;
                    Step(-1);
                    break;

                case Key.Left:
                    if (AnchorElement is MenuItem parent)
                    {
                        args.Handled = true;
                        Close();
                        parent.Focus();
                    }

                    break;
            }
        }

        private void Step(int direction)
        {
            var items = new List<MenuItem>(Items);

            if (items.Count == 0)
            {
                return;
            }

            int index = items.FindIndex(i => i.Host != null && i.Host.FocusedElement == i);
            int next = index < 0
                ? (direction > 0 ? 0 : items.Count - 1)
                : (index + direction + items.Count) % items.Count;

            items[next].Focus();
        }
    }
}
