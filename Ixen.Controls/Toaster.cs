using Ixen.Core;
using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Collections.Generic;

namespace Ixen.Controls
{
    public class Toaster : VisualElement
    {
        public const string STACK = "ToastStack";
        public const string TOAST = "Toast";
        public const string MESSAGE = "ToastMessage";
        public const string ACTION = "ToastAction";
        public const string SHOWN = "shown";
        public const string CLOSABLE = "closable";

        public event EventHandler<EventArgs> Dismissed;

        private readonly VisualElement _stack;
        private readonly List<Entry> _shown = new();
        private readonly Queue<Entry> _queue = new();

        private ToastPlacement _placement;
        private bool _dismissOnClick;

        private sealed class Entry
        {
            internal string Message;
            internal string Action;
            internal Action OnAction;
            internal ToastKind Kind;
            internal int? Duration;
            internal VisualElement Toast;
            internal Button ActionButton;
            internal IDisposable Timer;
            internal bool Hovered;
        }

        public Toaster()
        {
            TypeName = nameof(Toaster);

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Fixed };
            Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };

            _stack = new VisualElement { TypeName = STACK };
            _stack.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            _stack.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Percents, Value = 100 };
            _stack.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };
            _stack.Styles.Left = new LeftStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            _stack.Styles.PointerEvents = new PointerEventsStyleDescriptor { Value = PointerEvents.None };

            AddChild(_stack);
            Place();
        }

        public int Duration { get; set; } = 4000;

        public int MaxVisible { get; set; } = 1;

        public int LeaveDuration { get; set; } = 200;

        public ToastPlacement Placement
        {
            get => _placement;
            set
            {
                if (_placement == value)
                {
                    return;
                }

                _placement = value;
                Place();
            }
        }

        public bool DismissOnClick
        {
            get => _dismissOnClick;
            set
            {
                if (_dismissOnClick == value)
                {
                    return;
                }

                _dismissOnClick = value;

                foreach (Entry entry in _shown)
                {
                    entry.Toast.ToggleState(CLOSABLE, value);
                    entry.Toast.Invalidate();
                }
            }
        }

        public bool IsShowing => _shown.Count > 0;

        public string Message => _shown.Count > 0 ? _shown[_shown.Count - 1].Message : null;

        public IReadOnlyList<string> Messages
        {
            get
            {
                var messages = new List<string>(_shown.Count);

                foreach (Entry entry in _shown)
                {
                    messages.Add(entry.Message);
                }

                return messages;
            }
        }

        public int Pending => _queue.Count;

        public VisualElement Stack => _stack;

        public IReadOnlyList<VisualElement> Toasts
        {
            get
            {
                var toasts = new List<VisualElement>(_shown.Count);

                foreach (Entry entry in _shown)
                {
                    toasts.Add(entry.Toast);
                }

                return toasts;
            }
        }

        public void Show(string message, ToastKind kind = ToastKind.Info, int? duration = null)
            => Add(new Entry { Message = message, Kind = kind, Duration = duration });

        public void Show(string message, string action, Action onAction = null, ToastKind kind = ToastKind.Info, int? duration = null)
            => Add(new Entry { Message = message, Action = action, OnAction = onAction, Kind = kind, Duration = duration });

        public void Dismiss()
        {
            if (_shown.Count > 0)
            {
                Dismiss(_shown[0]);
            }
        }

        public void Dismiss(VisualElement toast)
        {
            foreach (Entry entry in _shown)
            {
                if (entry.Toast == toast)
                {
                    Dismiss(entry);

                    return;
                }
            }
        }

        public void DismissAll()
        {
            _queue.Clear();

            while (_shown.Count > 0)
            {
                Dismiss(_shown[0]);
            }
        }

        private void Add(Entry entry)
        {
            if (string.IsNullOrEmpty(entry.Message))
            {
                return;
            }

            if (MaxVisible > 0 && _shown.Count >= MaxVisible)
            {
                _queue.Enqueue(entry);

                return;
            }

            Present(entry);
        }

        private void Dismiss(Entry entry)
        {
            entry.Timer?.Dispose();
            entry.Timer = null;

            _shown.Remove(entry);
            Leave(entry.Toast);

            while (_queue.Count > 0 && (MaxVisible <= 0 || _shown.Count < MaxVisible))
            {
                Present(_queue.Dequeue());
            }

            Dismissed?.Invoke(this, EventArgs.Empty);
        }

        private void Present(Entry entry)
        {
            VisualElement toast = Build(entry);

            entry.Toast = toast;
            _shown.Add(entry);
            _stack.AddChild(toast);

            IElementHost host = Host;

            if (host == null || host.ReducedMotion)
            {
                Reveal(entry);
            }
            else
            {
                host.Post(() => Host?.Post(() => Reveal(entry)));
            }

            Schedule(entry);
        }

        private VisualElement Build(Entry entry)
        {
            var toast = new VisualElement { TypeName = TOAST, Role = AccessibleRole.Group };
            toast.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };
            toast.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Content };
            toast.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Content };
            toast.AddState(entry.Kind.ToString().ToLowerInvariant());

            if (_dismissOnClick)
            {
                toast.AddState(CLOSABLE);
            }

            toast.AddChild(new VisualElement { TypeName = MESSAGE, Text = entry.Message, LiveRegion = LiveRegionKind.Polite });

            if (!string.IsNullOrEmpty(entry.Action))
            {
                entry.ActionButton = new Button { TypeName = ACTION, Text = entry.Action };
                entry.ActionButton.PointerClick += (sender, args) => OnAction(entry, args);
                toast.AddChild(entry.ActionButton);
            }

            toast.PointerEnter += (sender, args) => OnEnter(entry);
            toast.PointerLeave += (sender, args) => OnLeave(entry);
            toast.PointerClick += (sender, args) => OnClick(entry, args);

            return toast;
        }

        private void Reveal(Entry entry)
        {
            if (!_shown.Contains(entry))
            {
                return;
            }

            entry.Toast.AddState(SHOWN);
            entry.Toast.Invalidate();
        }

        private void Leave(VisualElement toast)
        {
            toast.ToggleState(SHOWN, false);
            toast.Role = AccessibleRole.Presentation;
            toast.Invalidate();

            IElementHost host = Host;
            IScheduler scheduler = host?.Scheduler;

            if (scheduler == null || host.ReducedMotion || LeaveDuration <= 0)
            {
                _stack.RemoveChild(toast);

                return;
            }

            scheduler.Schedule(LeaveDuration, false, () =>
            {
                if (toast.Parent == _stack)
                {
                    _stack.RemoveChild(toast);
                }
            });
        }

        private void Place()
        {
            bool top = _placement == ToastPlacement.TopCenter
                || _placement == ToastPlacement.TopLeft
                || _placement == ToastPlacement.TopRight;

            ContentAlign horizontal = _placement switch
            {
                ToastPlacement.BottomLeft or ToastPlacement.TopLeft => ContentAlign.Left,
                ToastPlacement.BottomRight or ToastPlacement.TopRight => ContentAlign.Right,
                _ => ContentAlign.Center
            };

            _stack.Styles.Top = top ? new TopStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 } : new TopStyleDescriptor();
            _stack.Styles.Bottom = top ? new BottomStyleDescriptor() : new BottomStyleDescriptor { Unit = SizeUnit.Pixels, Value = 0 };
            _stack.Styles.ContentAlign = new ContentAlignStyleDescriptor
            {
                Horizontal = horizontal,
                Vertical = top ? ContentVAlign.Top : ContentVAlign.Bottom
            };

            _stack.Invalidate();
        }

        private int DurationOf(Entry entry) => entry.Duration ?? Duration;

        private void Schedule(Entry entry)
        {
            entry.Timer?.Dispose();
            entry.Timer = null;

            IScheduler scheduler = Host?.Scheduler;

            if (scheduler == null || DurationOf(entry) <= 0 || entry.Hovered || !_shown.Contains(entry))
            {
                return;
            }

            entry.Timer = scheduler.Schedule(DurationOf(entry), false, () => Expire(entry));
        }

        private void Expire(Entry entry)
        {
            entry.Timer = null;

            if (!_shown.Contains(entry))
            {
                return;
            }

            if (entry.ActionButton != null && Host?.FocusedElement == entry.ActionButton)
            {
                Schedule(entry);

                return;
            }

            Dismiss(entry);
        }

        private void OnEnter(Entry entry)
        {
            entry.Hovered = true;
            entry.Timer?.Dispose();
            entry.Timer = null;
        }

        private void OnLeave(Entry entry)
        {
            entry.Hovered = false;

            Schedule(entry);
        }

        private void OnAction(Entry entry, PointerEventArgs args)
        {
            args.Handled = true;

            if (!_shown.Contains(entry))
            {
                return;
            }

            Dismiss(entry);

            entry.OnAction?.Invoke();
        }

        private void OnClick(Entry entry, PointerEventArgs args)
        {
            if (!_dismissOnClick || !_shown.Contains(entry))
            {
                return;
            }

            args.Handled = true;

            Dismiss(entry);
        }

        protected override void OnHostChanged()
        {
            base.OnHostChanged();

            foreach (Entry entry in _shown)
            {
                if (Host == null)
                {
                    entry.Timer?.Dispose();
                    entry.Timer = null;
                }
                else
                {
                    if (!entry.Toast.HasState(SHOWN))
                    {
                        Reveal(entry);
                    }

                    if (entry.Timer == null)
                    {
                        Schedule(entry);
                    }
                }
            }
        }
    }
}
