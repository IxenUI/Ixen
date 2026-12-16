using Ixen.Core.Input;
using System;
using System.Collections.Generic;

namespace Ixen.Core.Visual
{
    public class VisualElement : BoxedElement
    {
        public event EventHandler<PointerEventArgs> PointerDown;
        public event EventHandler<PointerEventArgs> PointerUp;
        public event EventHandler<PointerEventArgs> PointerMove;
        public event EventHandler<PointerEventArgs> PointerClick;

        internal bool HandlesClick => PointerClick != null;

        internal bool TakesFocus
            => Focusable || (HandlesClick && Accessibility.AccessibilityTree.ClicksLikeAButton(this));
        public event EventHandler<PointerEventArgs> PointerEnter;
        public event EventHandler<PointerEventArgs> PointerLeave;
        public event EventHandler<WheelEventArgs> PointerWheel;
        public event EventHandler<PointerEventArgs> PointerDoubleClick;
        public event EventHandler<PointerEventArgs> PointerLongPress;
        public event EventHandler<ContextEventArgs> ContextRequested;
        public event EventHandler<DragEventArgs> PointerDragStart;
        public event EventHandler<DragEventArgs> PointerDrag;
        public event EventHandler<DragEventArgs> PointerDragEnd;
        public event EventHandler<PinchEventArgs> PointerPinchStart;
        public event EventHandler<PinchEventArgs> PointerPinch;
        public event EventHandler<PinchEventArgs> PointerPinchEnd;
        public event EventHandler<DragEventArgs> DragEnter;
        public event EventHandler<DragEventArgs> DragOver;
        public event EventHandler<DragEventArgs> DragLeave;
        public event EventHandler<DragEventArgs> Drop;

        public bool WindowDrag { get; set; }

        public bool MaximizeButton { get; set; }

        internal bool TakesPointer
            => Focusable || _command != null || LabelFor != null
                || PointerDown != null || PointerUp != null || PointerClick != null
                || PointerDoubleClick != null || PointerLongPress != null || PointerDragStart != null
                || ContextRequested != null;

        public bool HandlesContext => ContextRequested != null;

        protected internal virtual VisualElement ContextAnchor => null;

        internal void RaisePointerDown(PointerEventArgs args) => PointerDown?.Invoke(this, args);
        internal void RaisePointerUp(PointerEventArgs args) => PointerUp?.Invoke(this, args);
        internal void RaisePointerMove(PointerEventArgs args) => PointerMove?.Invoke(this, args);
        internal void RaisePointerClick(PointerEventArgs args)
        {
            PointerClick?.Invoke(this, args);

            if (_command != null && IsEnabled)
            {
                args.Handled = true;

                _command.Execute(_commandParameter);
                return;
            }

            if (LabelFor != null && !args.Handled)
            {
                RedirectClick(args);
            }
        }

        private static bool _redirecting;

        public string LabelFor { get; set; }

        internal VisualElement LabelTarget
        {
            get
            {
                if (string.IsNullOrEmpty(LabelFor))
                {
                    return null;
                }

                for (VisualElement scope = this; scope != null; scope = scope.Parent)
                {
                    VisualElement found = scope.FindByName(LabelFor);

                    if (found != null && found != this)
                    {
                        return found;
                    }
                }

                return null;
            }
        }

        internal static VisualElement CaptionTargetOf(VisualElement element)
        {
            for (VisualElement caption = element; caption != null; caption = caption.Parent)
            {
                if (caption.LabelFor == null)
                {
                    continue;
                }

                VisualElement target = caption.LabelTarget;

                return target != null && target.IsEnabled && !target.IsHiddenInTree ? target : null;
            }

            return null;
        }

        private void RedirectClick(PointerEventArgs args)
        {
            VisualElement target = LabelTarget;

            if (target == null || _redirecting || !target.IsEnabled || target.IsHiddenInTree)
            {
                return;
            }

            for (VisualElement source = args.Source; source != null; source = source.Parent)
            {
                if (source == target)
                {
                    return;
                }
            }

            args.Handled = true;
            _redirecting = true;

            try
            {
                if (target.TakesFocus)
                {
                    Host?.Focus(target);
                }

                target.PerformClick();
            }
            finally
            {
                _redirecting = false;
            }
        }
        internal void RaisePointerEnter(PointerEventArgs args) => PointerEnter?.Invoke(this, args);
        internal void RaisePointerLeave(PointerEventArgs args) => PointerLeave?.Invoke(this, args);
        internal void RaisePointerWheel(WheelEventArgs args) => PointerWheel?.Invoke(this, args);
        internal void RaisePointerDoubleClick(PointerEventArgs args) => PointerDoubleClick?.Invoke(this, args);
        internal void RaisePointerLongPress(PointerEventArgs args) => PointerLongPress?.Invoke(this, args);
        internal void RaiseContextRequested(ContextEventArgs args) => ContextRequested?.Invoke(this, args);
        internal void RaisePointerDragStart(DragEventArgs args) => PointerDragStart?.Invoke(this, args);
        internal void RaisePointerDrag(DragEventArgs args) => PointerDrag?.Invoke(this, args);
        internal void RaisePointerDragEnd(DragEventArgs args) => PointerDragEnd?.Invoke(this, args);
        internal void RaisePointerPinchStart(PinchEventArgs args) => PointerPinchStart?.Invoke(this, args);
        internal void RaisePointerPinch(PinchEventArgs args) => PointerPinch?.Invoke(this, args);
        internal void RaisePointerPinchEnd(PinchEventArgs args) => PointerPinchEnd?.Invoke(this, args);
        internal void RaiseDragEnter(DragEventArgs args) => DragEnter?.Invoke(this, args);
        internal void RaiseDragOver(DragEventArgs args) => DragOver?.Invoke(this, args);
        internal void RaiseDragLeave(DragEventArgs args) => DragLeave?.Invoke(this, args);
        internal void RaiseDrop(DragEventArgs args) => Drop?.Invoke(this, args);

        public event EventHandler<KeyEventArgs> KeyDown;
        public event EventHandler<KeyEventArgs> KeyUp;
        public event EventHandler<TextInputEventArgs> TextInput;
        public event EventHandler<EventArgs> GotFocus;
        public event EventHandler<EventArgs> LostFocus;

        internal void RaiseKeyDown(KeyEventArgs args) => KeyDown?.Invoke(this, args);
        internal void RaiseKeyUp(KeyEventArgs args) => KeyUp?.Invoke(this, args);
        internal void RaiseTextInput(TextInputEventArgs args) => TextInput?.Invoke(this, args);
        internal void RaiseGotFocus() => GotFocus?.Invoke(this, EventArgs.Empty);
        internal void RaiseLostFocus() => LostFocus?.Invoke(this, EventArgs.Empty);

        private bool _enabled = true;

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value)
                {
                    return;
                }

                _enabled = value;

                SyncDisabledState();
            }
        }

        public bool IsEnabled
        {
            get
            {
                for (VisualElement element = this; element != null; element = element.Parent)
                {
                    if (!element._enabled || !element.CommandEnabled)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private Components.Command _command;
        private string _commandText;
        private bool _commandShortcut;

        public Components.Command Command
        {
            get => _command;
            set
            {
                if (_command == value)
                {
                    SyncAllowed();
                    return;
                }

                if (_command != null)
                {
                    _command.Changed -= OnCommandChanged;
                }

                _command = value;

                if (_command != null && Host != null)
                {
                    _command.Changed += OnCommandChanged;
                }

                SyncCommand();
            }
        }

        private bool _commandAllowed = true;
        private object _commandParameter;

        public object CommandParameter
        {
            get => _commandParameter;
            set
            {
                _commandParameter = value;

                SyncAllowed();
            }
        }

        private bool CommandEnabled => _command == null || _commandAllowed;

        private void OnCommandChanged(object sender, EventArgs args) => SyncCommand();

        private void ListenToCommand(bool attached)
        {
            if (_command == null)
            {
                return;
            }

            _command.Changed -= OnCommandChanged;

            if (attached)
            {
                _command.Changed += OnCommandChanged;

                SyncCommand();
            }
        }

        private void SyncCommand()
        {
            string label = _command?.Label;

            if (label != null && (string.IsNullOrEmpty(_text) || _text == _commandText))
            {
                Text = label;
                _commandText = label;
            }
            else if (label == null && _commandText != null && _text == _commandText)
            {
                Text = null;
                _commandText = null;
            }

            string shortcut = _command?.Shortcut;

            if (shortcut != null && (_shortcut == null || _commandShortcut))
            {
                Shortcut = shortcut;
                _commandShortcut = true;
            }
            else if (shortcut == null && _commandShortcut)
            {
                Shortcut = null;
                _commandShortcut = false;
            }

            SyncAllowed();
            CommandUpdated();
        }

        protected virtual void CommandUpdated()
        {
        }

        private void SyncAllowed()
        {
            _commandAllowed = _command == null || _command.CanExecute(_commandParameter);

            SyncDisabledState();
        }

        private void SyncDisabledState()
            => ToggleState(Ixen.Core.Visual.Styles.StyleStates.DISABLED, !(_enabled && CommandEnabled));

        internal bool IsHidden
            => StylesHandlers != null
                && StylesHandlers.Visibility.Descriptor.Value == Ixen.Core.Visual.Styles.Descriptors.Visibility.Hidden;

        public bool ShortcutsWhenHidden { get; set; }

        internal bool ShortcutReachable
        {
            get
            {
                for (VisualElement element = this; element != null; element = element.Parent)
                {
                    if (element.IsHidden && !element.ShortcutsWhenHidden)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        internal bool IsHiddenInTree
        {
            get
            {
                for (VisualElement element = this; element != null; element = element.Parent)
                {
                    if (element.IsHidden)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public void Focus() => Host?.Focus(this);

        public void PerformClick() => Input.PointerDispatcher.Invoke(this);

        public bool Focusable { get; set; }

        public bool FocusOnPress { get; set; } = true;

        public bool Selected
        {
            get => HasState(Ixen.Core.Visual.Styles.StyleStates.SELECTED);
            set => ToggleState(Ixen.Core.Visual.Styles.StyleStates.SELECTED, value);
        }

        public int TabIndex { get; set; }
        public bool Modal { get; set; }
        public bool AllowDrop { get; set; }

        private bool _inheritsFromRoot;

        public bool InheritsFromRoot
        {
            get => _inheritsFromRoot;
            set
            {
                if (value == _inheritsFromRoot)
                {
                    return;
                }

                _inheritsFromRoot = value;

                Invalidate();
            }
        }

        private string _shortcut;
        private Input.KeyShortcut _parsedShortcut;

        public string Shortcut
        {
            get => _shortcut;
            set
            {
                string shortcut = string.IsNullOrWhiteSpace(value) ? null : value;

                if (shortcut == _shortcut)
                {
                    return;
                }

                _parsedShortcut = shortcut == null
                    ? default
                    : Input.KeyShortcut.Parse(shortcut);
                _shortcut = shortcut;

                InvalidateLayout();
            }
        }

        internal bool HasShortcut => _shortcut != null;

        public string ShortcutText
            => Input.KeyShortcut.Describe(_shortcut,
                Host == null ? Input.KeyShortcut.DEFAULT_ACCELERATOR : Host.AcceleratorModifier);

        internal bool MatchesShortcut(Input.Key key, Input.KeyModifiers modifiers,
            Input.KeyModifiers accelerator)
            => _shortcut != null && _parsedShortcut.Matches(key, modifiers, accelerator);

        public Accessibility.AccessibleRole Role { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }

        private string _error;

        public string Error
        {
            get => _error;
            set
            {
                if (_error == value)
                {
                    return;
                }

                _error = value;
                Invalid = !string.IsNullOrEmpty(value);
            }
        }

        private bool _invalid;

        public bool Invalid
        {
            get => _invalid;
            set
            {
                if (_invalid == value)
                {
                    return;
                }

                _invalid = value;

                ToggleState(Ixen.Core.Visual.Styles.StyleStates.INVALID, value);
            }
        }
        public Accessibility.LiveRegionKind LiveRegion { get; set; }

        private bool _scrollable;

        public bool Scrollable
        {
            get => _scrollable;
            set
            {
                if (_scrollable == value)
                {
                    return;
                }

                _scrollable = value;

                if (value)
                {
                    EnsureScrollbar(true);
                    EnsureScrollbar(false);
                }

                InvalidateLayout();
            }
        }

        private float _scrollX;
        private float _scrollY;
        private float _overscrollX;
        private float _overscrollY;

        public float ScrollX
        {
            get => _scrollX;
            set
            {
                StopSmoothScroll();
                SetScroll(value, _scrollY);
            }
        }

        public float ScrollY
        {
            get => _scrollY;
            set
            {
                StopSmoothScroll();
                SetScroll(_scrollX, value);
            }
        }

        public float OverscrollX => _overscrollX;

        public float OverscrollY => _overscrollY;

        internal void SetOverscroll(float x, float y)
        {
            if (_overscrollX == x && _overscrollY == y)
            {
                return;
            }

            _overscrollX = x;
            _overscrollY = y;

            InvalidateLayout();
        }

        internal float ScrollExtentWidth { get; set; }
        internal float ScrollExtentHeight { get; set; }

        internal float LayoutOffsetX { get; set; }
        internal float LayoutOffsetY { get; set; }

        internal Components.Component Owner { get; set; }

        internal const float OVERFLOW_SLACK = 0.01f;

        internal static bool Overflows(float extent, float viewport) => extent - viewport > OVERFLOW_SLACK;

        internal float MaxScrollX
            => Overflows(ScrollExtentWidth, ContentWidth) ? ScrollExtentWidth - ContentWidth : 0;

        internal float MaxScrollY
            => Overflows(ScrollExtentHeight, ContentHeight) ? ScrollExtentHeight - ContentHeight : 0;

        internal const int SMOOTH_SCROLL_DURATION = 240;

        public void ScrollBy(float deltaX, float deltaY)
        {
            StopSmoothScroll();
            SetScroll(_scrollX + deltaX, _scrollY + deltaY);
        }

        internal bool ScrollsSmoothly
            => StylesHandlers != null && StylesHandlers.ScrollBehavior.Descriptor.IsDeclared;

        private bool _persistScroll;

        public bool PersistScroll
        {
            get => _persistScroll;
            set
            {
                if (_persistScroll == value)
                {
                    return;
                }

                _persistScroll = value;

                if (value)
                {
                    (Host as IxenSurface)?.RecallScroll(this);
                }
            }
        }

        private string _scrollKey;

        public string ScrollKey
        {
            get => _scrollKey;
            set
            {
                if (string.Equals(value, _scrollKey))
                {
                    return;
                }

                IxenSurface surface = PersistScroll ? Host as IxenSurface : null;

                surface?.RememberScroll(this);

                _scrollKey = value;

                surface?.RecallScroll(this, true);
            }
        }

        internal string ScrollMemoryPath;

        internal float ScrollToKeep => IsRestoringScroll ? RestoringScrollY : _scrollY;

        internal float ScrollToKeepX => IsRestoringScroll ? RestoringScrollX : _scrollX;

        internal float RestoringScrollX = float.NaN;
        internal float RestoringScrollY = float.NaN;

        internal bool IsRestoringScroll => !float.IsNaN(RestoringScrollY);

        internal void RestoreScroll(float x, float y)
        {
            RestoringScrollX = x < 0 ? 0 : x;
            RestoringScrollY = y < 0 ? 0 : y;

            InvalidateLayout();
        }

        internal void ApplyRestoringScroll()
        {
            if (!IsRestoringScroll)
            {
                return;
            }

            float maxX = MaxScrollX;
            float maxY = MaxScrollY;

            _scrollX = Clamp(RestoringScrollX, maxX);
            _scrollY = Clamp(RestoringScrollY, maxY);

            if (maxX >= RestoringScrollX && maxY >= RestoringScrollY)
            {
                CancelScrollRestore();
            }
        }

        private void CancelScrollRestore()
        {
            RestoringScrollX = float.NaN;
            RestoringScrollY = float.NaN;
        }

        internal void RequestScroll(float deltaX, float deltaY)
        {
            CancelScrollRestore();

            if (!ScrollsSmoothly)
            {
                ScrollBy(deltaX, deltaY);
                return;
            }

            ScrollTransition scroll = Animations.ScrollFor();

            float toX = Clamp((scroll.Running ? scroll.ToX : _scrollX) + deltaX, MaxScrollX);
            float toY = Clamp((scroll.Running ? scroll.ToY : _scrollY) + deltaY, MaxScrollY);

            if (toX == _scrollX && toY == _scrollY)
            {
                StopSmoothScroll();
                return;
            }

            scroll.Start(_scrollX, _scrollY, toX, toY,
                SMOOTH_SCROLL_DURATION / ElementAnimations.TICK);

            Animations.Sync();
        }

        public void ScrollTo(float x, float y)
            => RequestScroll(x - PendingScrollX, y - PendingScrollY);

        internal float PendingScrollX
            => IsScrollingSmoothly ? _animations.Scroll.ToX : _scrollX;

        internal float PendingScrollY
            => IsScrollingSmoothly ? _animations.Scroll.ToY : _scrollY;

        internal bool IsScrollingSmoothly
            => _animations != null && _animations.Scroll != null && _animations.Scroll.Running;

        private void StopSmoothScroll()
        {
            if (_animations == null || _animations.Scroll == null)
            {
                return;
            }

            _animations.Scroll.Stop();
            _animations.Sync();
        }

        internal void ApplyScroll(float x, float y) => SetScroll(x, y);

        private void SetScroll(float x, float y)
        {
            CancelScrollRestore();


            if (x < 0)
            {
                x = 0;
            }

            if (y < 0)
            {
                y = 0;
            }

            if (_scrollX == x && _scrollY == y)
            {
                return;
            }

            _scrollX = x;
            _scrollY = y;

            InvalidateLayout();
        }

        internal void AnchorScroll(float y)
        {
            _scrollY = y;
        }

        public bool ScrollAnchoring { get; set; } = true;

        internal void ClampScroll()
        {
            _scrollX = Clamp(_scrollX, MaxScrollX);
            _scrollY = Clamp(_scrollY, MaxScrollY);

            if (!Scrollable)
            {
                _overscrollX = 0f;
                _overscrollY = 0f;
            }
        }

        private static float Clamp(float value, float max)
        {
            if (value < 0)
            {
                return 0;
            }

            return value > max ? max : value;
        }

        internal int ChildIndex { get; set; }

        internal bool ChildrenChanged { get; set; }

        internal bool IsQueryContainer { get; set; }

        internal const long UNKNOWN_SIGNATURE = -1;

        internal long ContainerSignature { get; set; } = UNKNOWN_SIGNATURE;
        internal List<VisualElement> Children { get; private set; } = new();

        public System.Collections.Generic.IReadOnlyList<VisualElement> ChildElements => Children;

        internal int GridColumn { get; set; }
        internal int GridRow { get; set; }
        internal int GridColumnSpan { get; set; } = 1;
        internal int GridRowSpan { get; set; } = 1;

        private float[] _gridColumns;
        private float[] _gridRows;
        private List<string> _textLines;

        internal List<string> TextLines => _textLines;

        private List<int> _paragraphEnds;

        internal List<int> ParagraphEnds => _paragraphEnds;

        internal List<int> EnsureParagraphEnds()
        {
            if (_paragraphEnds == null)
            {
                _paragraphEnds = new List<int>();
            }
            else
            {
                _paragraphEnds.Clear();
            }

            return _paragraphEnds;
        }

        internal List<string> EnsureTextLines()
        {
            if (_textLines == null)
            {
                _textLines = new List<string>();
            }
            else
            {
                _textLines.Clear();
            }

            return _textLines;
        }

        internal bool TextInFlow { get; set; }

        internal float TextExtent { get; set; }

        internal float TextSlotX { get; set; }

        internal float TextSlotY { get; set; }

        internal float TextSlotWidth { get; set; }

        internal float TextSlotHeight { get; set; }

        private TextLayoutCache _textLayout;

        internal TextLayoutCache TextLayout => _textLayout;

        internal bool MarqueeWanted { get; set; }

        internal int MarqueeTicks { get; set; }

        internal float MarqueeOffset { get; set; }

        internal TextLayoutCache EnsureTextLayout()
        {
            if (_textLayout == null)
            {
                _textLayout = new TextLayoutCache();
            }

            return _textLayout;
        }

        internal float[] GridColumns => _gridColumns;
        internal float[] GridRows => _gridRows;

        internal float[] EnsureGridColumns(int count)
        {
            if (_gridColumns == null || _gridColumns.Length != count)
            {
                _gridColumns = new float[count];
            }

            return _gridColumns;
        }

        internal float[] EnsureGridRows(int count)
        {
            if (_gridRows == null || _gridRows.Length != count)
            {
                _gridRows = new float[count];
            }

            return _gridRows;
        }

        public VisualElement Parent { get; private set; }
        internal DimensionalElement Clip { get; set; }
        internal bool MustRefreshStyles { get; set; } = true;

        internal bool NeedsRepaint { get; set; } = true;

        internal bool Painted;
        internal float PaintedLeft;
        internal float PaintedTop;
        internal float PaintedRight;
        internal float PaintedBottom;
        internal bool InTransformedTree;
        internal bool IsLayoutDirty { get; private set; } = true;

        private string _text;

        public virtual string Text
        {
            get => _text;
            set
            {
                if (_text == value)
                {
                    return;
                }

                _text = value;
                InvalidateLayout();
            }
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public string TypeName { get; set; }
        public VisualElementStylesDescriptors Styles { get; set; } = new();
        internal VisualElementStylesHandlers StylesHandlers { get; set; } = new();
        public List<string> Classes { get; set; } = new ();

        private string _boundClassText;
        private List<string> _boundClasses;

        private static readonly char[] _classSeparators = { ' ', '\t', '\r', '\n' };

        public void BindClasses(string classes)
        {
            if (string.Equals(classes, _boundClassText))
            {
                return;
            }

            _boundClassText = classes;

            string[] wanted = string.IsNullOrEmpty(classes)
                ? new string[0]
                : classes.Split(_classSeparators, StringSplitOptions.RemoveEmptyEntries);

            bool changed = false;

            if (_boundClasses != null)
            {
                foreach (string previous in _boundClasses)
                {
                    if (Array.IndexOf(wanted, previous) < 0 && Classes.Remove(previous))
                    {
                        changed = true;
                    }
                }
            }

            _boundClasses = new List<string>(wanted.Length);

            foreach (string name in wanted)
            {
                _boundClasses.Add(name);

                if (!Classes.Contains(name))
                {
                    Classes.Add(name);
                    changed = true;
                }
            }

            if (changed)
            {
                Invalidate();
            }
        }

        private List<VisualElement> _chrome;

        internal List<VisualElement> Chrome => _chrome;
        internal bool HasChrome => _chrome != null && _chrome.Count > 0;

        internal Scrollbar EnsureScrollbar(bool vertical)
        {
            if (_chrome != null)
            {
                foreach (VisualElement element in _chrome)
                {
                    if (element is Scrollbar existing && existing.IsVertical == vertical)
                    {
                        return existing;
                    }
                }
            }

            var bar = new Scrollbar(vertical);
            AddChrome(bar);

            return bar;
        }

        public IElementHost Host { get; private set; }

        internal void AttachHost(IElementHost host)
        {
            if (Host == host)
            {
                return;
            }

            IElementHost previous = Host;

            if (PersistScroll)
            {
                (previous as IxenSurface)?.RememberScroll(this);
            }

            Host = host;

            if (PersistScroll)
            {
                (host as IxenSurface)?.RecallScroll(this);
            }

            ListenToCommand(host != null);
            OnHostChanged();

            if (MarqueeWanted)
            {
                (previous as IxenSurface)?.SyncMarquee(this);
                (host as IxenSurface)?.SyncMarquee(this);
            }

            if (host == null)
            {
                previous?.ElementDetached(this);
            }

            Owner?.HostChanged();

            foreach (VisualElement child in Children)
            {
                child.AttachHost(host);
            }

            if (_chrome == null)
            {
                return;
            }

            foreach (VisualElement chrome in _chrome)
            {
                chrome.AttachHost(host);
            }
        }

        internal void DetachHost() => AttachHost(null);

        protected internal virtual void OnPrepass(float viewportWidth, float viewportHeight)
        {
        }

        protected internal virtual bool PrepassFollowsSize => false;

        protected internal virtual bool OnMeasured() => false;

        internal float PrepassWidth { get; set; } = float.NaN;

        internal float PrepassHeight { get; set; } = float.NaN;

        internal float PrepassScrollY { get; set; }

        protected internal virtual void OnHostChanged()
        {
            if (Host == null)
            {
                _animations?.Stop();
            }
        }

        internal bool IsOverlay
            => Parent != null
                && StylesHandlers != null
                && Computers.MeasureComputer.LayoutTypeOf(this)
                    == Ixen.Core.Visual.Styles.Descriptors.LayoutType.Fixed;

        private VisualElement _anchorElement;
        private bool _hasAnchorPoint;

        public VisualElement AnchorElement
        {
            get => _anchorElement;
            set
            {
                _anchorElement = value;

                if (value != null)
                {
                    _hasAnchorPoint = false;
                }
            }
        }

        public void AnchorAt(float x, float y)
        {
            _anchorElement = null;
            _hasAnchorPoint = true;
            AnchorPointX = x;
            AnchorPointY = y;

            InvalidateLayout();
        }

        public void ClearAnchorPoint()
        {
            _hasAnchorPoint = false;

            InvalidateLayout();
        }

        internal bool HasAnchorPoint => _hasAnchorPoint;

        internal float AnchorPointX { get; private set; }

        internal float AnchorPointY { get; private set; }

        public string AccessibleValue { get; set; }

        public float ContentX
            => X + PaddingLeft + BorderInsideLeft - ScrollX - _overscrollX;

        public float ContentY
            => Y + PaddingTop + BorderInsideTop - ScrollY - _overscrollY;

        internal bool IsAnchored
            => AnchorElement != null
                || _hasAnchorPoint
                || (StylesHandlers != null
                    && !string.IsNullOrEmpty(StylesHandlers.Anchor.Descriptor.Name));

        internal bool HasFilter
            => StylesHandlers != null && StylesHandlers.Filter.Descriptor.IsDeclared;

        internal bool HasBackdropFilter
            => StylesHandlers != null && StylesHandlers.BackdropFilter.Descriptor.IsDeclared;

        internal bool HasTransform
        {
            get
            {
                if (StylesHandlers == null)
                {
                    return false;
                }

                if (StylesHandlers.Transform.Descriptor.IsDeclared)
                {
                    return true;
                }

                Styles.Descriptors.TransformStyleDescriptor animated = AnimatedTransform();

                return animated != null && animated.IsDeclared;
            }
        }

        private List<VisualElement> _overlays;

        internal List<VisualElement> Overlays => _overlays ?? (_overlays = new List<VisualElement>());

        internal bool HasOverlays => _overlays != null && _overlays.Count > 0;

        private List<VisualElement> _shortcuts;

        internal List<VisualElement> Shortcuts => _shortcuts ?? (_shortcuts = new List<VisualElement>());

        internal bool HasDropTargets { get; set; }

        internal bool HasShortcuts => _shortcuts != null && _shortcuts.Count > 0;

        private ElementAnimations _animations;

        internal bool HasAnimations => _animations != null;

        internal ElementAnimations Animations
            => _animations ?? (_animations = new ElementAnimations(this));

        internal Rendering.Brush AnimatedBrush(string identifier)
        {
            ColorTransition transition = _animations?.For(identifier);

            return transition != null && (transition.Running || transition.Held)
                ? transition.Brush
                : null;
        }

        public event EventHandler<TransitionEventArgs> TransitionEnded;

        internal bool HasTransitionEndedHandler => TransitionEnded != null;

        internal void RaiseTransitionEnded(TransitionEventArgs args) => TransitionEnded?.Invoke(this, args);

        public event EventHandler<AnimationEventArgs> AnimationEnded;

        internal bool HasAnimationEndedHandler => AnimationEnded != null;

        internal void RaiseAnimationEnded(AnimationEventArgs args) => AnimationEnded?.Invoke(this, args);

        internal Styles.Descriptors.SizeStyleDescriptor AnimatedSize(string identifier)
        {
            SizeTransition transition = _animations?.SizeIfAny(identifier);

            return transition != null && (transition.Running || transition.Held) ? transition.Descriptor : null;
        }

        internal float AnimatedOpacity(float declared)
        {
            SizeTransition transition = _animations?.Opacity;

            return transition != null && (transition.Running || transition.Held) ? transition.Current : declared;
        }

        internal Styles.Descriptors.TransformStyleDescriptor AnimatedTransform()
        {
            TransformTransition transition = _animations?.Transform;

            return transition != null && (transition.Running || transition.Held)
                ? transition.Descriptor
                : null;
        }

        internal Rendering.Pen AnimatedPen(string identifier, Rendering.Pen source)
        {
            ColorTransition transition = _animations?.For(identifier);

            return transition != null && (transition.Running || transition.Held)
                ? transition.PenLike(source)
                : null;
        }

        private static readonly List<VisualElement> _noChrome = new List<VisualElement>();

        public IReadOnlyList<VisualElement> ChromeElements => _chrome ?? _noChrome;

        public void AddChrome(VisualElement element)
        {
            CheckAdoptable(element);

            if (element.Parent != null)
            {
                throw new InvalidOperationException(
                    $"Cannot add '{Naming(element)}' as chrome of '{Naming(this)}': it already belongs to "
                    + $"'{Naming(element.Parent)}'. Remove it from there first.");
            }

            if (_chrome == null)
            {
                _chrome = new List<VisualElement>();
            }

            element.Parent = this;
            element.MarkStylesDirty();
            element.AttachHost(Host);
            _chrome.Add(element);

            InvalidateLayout();
        }

        public bool RemoveChrome(VisualElement element)
        {
            if (element == null || _chrome == null || !_chrome.Remove(element))
            {
                return false;
            }

            element.Parent = null;
            element.DetachHost();

            InvalidateLayout();

            return true;
        }

        protected virtual VisualElement ContentHost => this;

        internal const int MAX_DEPTH = 512;

        private void CheckAdoptable(VisualElement element)
        {
            if (element == null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            int depth = 1;

            for (VisualElement ancestor = this; ancestor != null; ancestor = ancestor.Parent)
            {
                if (ancestor == element)
                {
                    throw new InvalidOperationException(
                        $"Cannot add '{Naming(element)}' under '{Naming(this)}': it is the element "
                        + "itself or one of its ancestors, and the tree would contain a cycle. Every "
                        + "pass over the tree is recursive, so that is a StackOverflowException "
                        + "rather than an exception you could catch.");
                }

                depth++;
            }

            if (depth > MAX_DEPTH)
            {
                throw new InvalidOperationException(
                    $"Cannot add '{Naming(element)}': the tree would be {depth} levels deep and "
                    + $"the limit is {MAX_DEPTH}. The layout passes are recursive and the stack "
                    + "gives out somewhere around a thousand levels, which is not an exception "
                    + "anything can recover from.");
            }
        }

        private static string Naming(VisualElement element)
            => element.Name ?? element.TypeName ?? element.GetType().Name;

        public void AddChild(VisualElement element)
        {
            CheckAdoptable(element);

            if (ContentHost != this && ContentHost != element)
            {
                ContentHost.AddChild(element);
                return;
            }

            element.Parent = this;
            element.Invalidate();
            element.AttachHost(Host);
            Children.Add(element);
            ComputeChildrenIndexes();
        }

        public void AddChildren(params VisualElement[] elements)
        {
            foreach (VisualElement element in elements)
            {
                CheckAdoptable(element);
            }

            if (ContentHost != this)
            {
                ContentHost.AddChildren(elements);
                return;
            }

            foreach (VisualElement element in elements)
            {
                element.Parent = this;
                element.Invalidate();
                element.AttachHost(Host);
                Children.Add(element);
            }

            ComputeChildrenIndexes();
        }

        internal void Adopt(VisualElement element)
        {
            if (ContentHost != this && ContentHost != element)
            {
                ContentHost.Adopt(element);
                return;
            }

            element.Parent = this;
            element.Invalidate();
            element.AttachHost(Host);
        }

        internal void Release(VisualElement element)
        {
            element.Parent = null;
            element.DetachHost();
        }

        internal void SpliceChildren(int offset, int removeCount, List<VisualElement> insert)
        {
            if (ContentHost != this)
            {
                ContentHost.SpliceChildren(offset, removeCount, insert);
                return;
            }

            if (HoldsAlready(offset, removeCount, insert))
            {
                return;
            }

            if (removeCount > 0)
            {
                Children.RemoveRange(offset, removeCount);
            }

            if (insert != null && insert.Count > 0)
            {
                Children.InsertRange(offset, insert);
            }

            ComputeChildrenIndexes();
            InvalidateLayout();
        }

        private bool HoldsAlready(int offset, int count, List<VisualElement> wanted)
        {
            if (count != (wanted?.Count ?? 0))
            {
                return false;
            }

            for (int index = 0; index < count; index++)
            {
                if (!ReferenceEquals(Children[offset + index], wanted[index]))
                {
                    return false;
                }
            }

            return true;
        }

        public void InsertChild(int index, VisualElement element)
        {
            CheckAdoptable(element);

            if (ContentHost != this && ContentHost != element)
            {
                ContentHost.InsertChild(index, element);
                return;
            }

            element.Parent = this;
            element.Invalidate();
            element.AttachHost(Host);

            Children.Insert(index < 0 || index > Children.Count ? Children.Count : index, element);
            ComputeChildrenIndexes();
        }

        public void RemoveChildAt(int index)
        {
            if (ContentHost != this)
            {
                ContentHost.RemoveChildAt(index);
                return;
            }

            if (index < 0 || index >= Children.Count)
            {
                return;
            }

            VisualElement element = Children[index];

            Children.RemoveAt(index);
            element.Parent = null;
            element.DetachHost();

            InvalidateLayout();
            ComputeChildrenIndexes();
        }

        public void RemoveChild(VisualElement element)
        {
            if (ContentHost != this)
            {
                ContentHost.RemoveChild(element);
                return;
            }

            if (Children.Remove(element))
            {
                element.Parent = null;
                element.DetachHost();
                InvalidateLayout();
            }

            ComputeChildrenIndexes();
        }

        private void ComputeChildrenIndexes()
        {
            ChildrenChanged = true;

            for (int i = 0; i < Children.Count; i++)
            {
                Children[i].ChildIndex = i;
            }
        }

        public List<string> States { get; private set; } = new();

        public bool HasState(string name)
            => name != null && States.Contains(name);

        public void AddState(string name)
        {
            if (name == null || States.Contains(name))
            {
                return;
            }

            States.Add(name);
            Invalidate();
        }

        public void RemoveState(string name)
        {
            if (name == null || !States.Remove(name))
            {
                return;
            }

            Invalidate();
        }

        public void ToggleState(string name, bool present)
        {
            if (present)
            {
                AddState(name);
                return;
            }

            RemoveState(name);
        }

        public bool HasClass(string name)
            => name != null && Classes.Contains(name);

        public void AddClass(string name)
        {
            if (name == null || Classes.Contains(name))
            {
                return;
            }

            Classes.Add(name);
            Invalidate();
        }

        public void RemoveClass(string name)
        {
            if (name == null || !Classes.Remove(name))
            {
                return;
            }

            Invalidate();
        }

        public void ToggleClass(string name, bool present)
        {
            if (present)
            {
                AddClass(name);
                return;
            }

            RemoveClass(name);
        }

        public bool ScrollIntoView(bool alignToTop = false)
        {
            if (!(Host is IxenSurface surface))
            {
                return false;
            }

            surface.RequestReveal(this, alignToTop);

            return true;
        }

        public VisualElement FindByName(string name)
        {
            if (name == null)
            {
                return null;
            }

            if (Name == name)
            {
                return this;
            }

            foreach (VisualElement child in Children)
            {
                VisualElement found = child.FindByName(name);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public void Invalidate()
        {
            MarkStylesDirty();
            InvalidateLayout();
        }

        public void InvalidateLayout()
        {
            NeedsRepaint = true;

            RequestLayout();
        }

        internal void RequestLayout()
        {
            IsLayoutDirty = true;

            for (VisualElement parent = Parent; parent != null && !parent.IsLayoutDirty; parent = parent.Parent)
            {
                parent.IsLayoutDirty = true;
            }
        }

        internal void InvalidateLayoutTree()
        {
            IsLayoutDirty = true;
            NeedsRepaint = true;

            foreach (VisualElement child in Children)
            {
                child.InvalidateLayoutTree();
            }

            if (!HasChrome)
            {
                return;
            }

            foreach (VisualElement chrome in Chrome)
            {
                chrome.InvalidateLayoutTree();
            }
        }

        private float _measuredWidth = float.NaN;
        private float _measuredHeight = float.NaN;
        private bool _measuredWidthIsDefinite;
        private bool _measuredHeightIsDefinite;

        internal bool MeasuredWith(float availableWidth, float availableHeight,
            bool widthIsDefinite, bool heightIsDefinite)
            => _measuredWidth == availableWidth
                && _measuredHeight == availableHeight
                && _measuredWidthIsDefinite == widthIsDefinite
                && _measuredHeightIsDefinite == heightIsDefinite;

        internal void RecordMeasure(float availableWidth, float availableHeight,
            bool widthIsDefinite, bool heightIsDefinite)
        {
            _measuredWidth = availableWidth;
            _measuredHeight = availableHeight;
            _measuredWidthIsDefinite = widthIsDefinite;
            _measuredHeightIsDefinite = heightIsDefinite;
        }

        internal void ClearLayoutDirty()
        {
            IsLayoutDirty = false;

            foreach (VisualElement child in Children)
            {
                child.ClearLayoutDirty();
            }
        }

        internal void MarkStylesDirty()
        {
            MustRefreshStyles = true;

            foreach (VisualElement child in Children)
            {
                child.MarkStylesDirty();
            }
        }
    }
}
