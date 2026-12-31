using Ixen.Core.Components;
using Ixen.Core.Input;
using Ixen.Core.Rendering;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Computers;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Descriptors;
using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Ixen.Core
{
    public sealed class IxenSurface : IElementHost
    {
        private static Color _clearColor = Color.Transparent;

        private ViewPort _viewPort = new();
        private int _deviceWidth;
        private int _deviceHeight;
        private readonly ImageStore _images = new();

        private StyleComputer _styleComputer = new();
        private MeasureComputer _measureComputer;
        private ArrangeComputer _arrangeComputer = new();
        private ClippingComputer _clippingComputer = new();
        private RendererContext _rendererContext = new();
        private VisualRenderer _renderer;
        private PointerDispatcher _pointerDispatcher = new();
        private KeyboardDispatcher _keyboardDispatcher = new();

        private VisualElement _root;
        private float _scale = 1;
        private float _fontScale = 1;
        private bool _visualDirty;

        private readonly ConcurrentQueue<Action> _posted = new ConcurrentQueue<Action>();
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;

        internal Action Wake { get; set; }
        internal Action<Exception> PostedError { get; set; }

        public bool IsOwnThread => Thread.CurrentThread.ManagedThreadId == _thread;

        public void Post(Action action)
        {
            if (action == null)
            {
                return;
            }

            _posted.Enqueue(action);
            Wake?.Invoke();
        }

        internal void RunPosted()
        {
            if (IsOwnThread)
            {
                DrainPosted();
            }
        }

        private void DrainPosted()
        {
            int pending = _posted.Count;

            while (pending > 0 && _posted.TryDequeue(out Action action))
            {
                pending--;

                try
                {
                    action();
                }
                catch (Exception error)
                {
                    if (PostedError == null)
                    {
                        throw;
                    }

                    PostedError(error);
                }
            }
        }

        public float Scale
        {
            get => _scale;
            set
            {
                float scale = value <= 0 ? 1 : value;

                if (_scale == scale)
                {
                    return;
                }

                bool relayText = FontSpec.LinearAt(_scale) != FontSpec.LinearAt(scale);

                _scale = scale;

                if (relayText)
                {
                    Root?.InvalidateLayoutTree();
                }
                else
                {
                    Root?.InvalidateLayout();
                }
            }
        }

        public float FontScale
        {
            get => _fontScale;
            set
            {
                float scale = value <= 0 ? 1 : value;

                if (_fontScale == scale)
                {
                    return;
                }

                _fontScale = scale;
                _preferencesChanged = true;
                Root?.InvalidateLayoutTree();
            }
        }

        public IxenSurfaceInitOptions InitOptions { get; private set; }

        private string _title;

        internal event Action TitleChanged;

        public string Title
        {
            get => _title;
            set
            {
                if (string.Equals(_title, value, StringComparison.Ordinal))
                {
                    return;
                }

                _title = value;

                TitleChanged?.Invoke();
            }
        }
        private StyleRegistry _styles;

        public StyleRegistry Styles
        {
            get => _styles ?? StyleRegistry.Default;
            set
            {
                if (Styles == value)
                {
                    return;
                }

                _styles = value;
                _mediaKnown = false;
                Root?.Invalidate();
            }
        }

        public StyleTokens Tokens => Styles.Tokens;

        public void SetToken(string name, string color)
        {
            Styles.Tokens.Set(name, color);
            Root?.Invalidate();
        }

        public void ResetToken(string name)
        {
            Styles.Tokens.Reset(name);
            Root?.Invalidate();
        }

        public void ResetTokens()
        {
            Styles.Tokens.ResetAll();
            Root?.Invalidate();
        }

        public VisualElement Root
        {
            get => _root;
            set
            {
                _root?.DetachHost();
                _root = value;
                _root?.AttachHost(this);
                _root?.Invalidate();
            }
        }

        internal IxenSurface(VisualElement root = null, IxenSurfaceInitOptions initOptions = null)
        {
            _measureComputer = new MeasureComputer(SkiaTextMeasurer.Default, _images);
            _renderer = new VisualRenderer(_images);

            _images.Poster = Post;
            _images.Arrived = () => Root?.InvalidateLayoutTree();
            _pointerDispatcher.Snapshot = SnapshotOf;

            InitOptions = initOptions ?? new();
            Root = root ?? new();
            Root.SetPosition(0, 0);
            Title = InitOptions.Title;
        }

        public IxenSurface (Component mainComponent, IxenSurfaceInitOptions initOptions = null)
            : this(mainComponent.Initialize(), initOptions)
        { }

        private readonly List<VisualElement> _showing = new List<VisualElement>();

        private static bool ShowsPicture(VisualElement element)
        {
            if (element is Image image && !string.IsNullOrEmpty(image.Source))
            {
                return true;
            }

            BackgroundStyleDescriptor background = element.StylesHandlers?.Background.Descriptor;

            if (background == null || !background.HasLayers)
            {
                return false;
            }

            List<BackgroundLayer> layers = background.Layers;

            for (int index = 0; index < layers.Count; index++)
            {
                if (!string.IsNullOrEmpty(layers[index].ImageUrl))
                {
                    return true;
                }
            }

            return false;
        }

        private readonly List<VisualElement> _wanting = new List<VisualElement>();

        private void KeepPicturesOnScreen()
        {
            Pictures(_wanting, false);
            Pictures(_showing, true);
        }

        private void Pictures(List<VisualElement> elements, bool onScreen)
        {
            for (int index = 0; index < elements.Count; index++)
            {
                VisualElement element = elements[index];

                if (element.Host != this || element.IsHiddenInTree)
                {
                    continue;
                }

                if (element is Image image && !string.IsNullOrEmpty(image.Source))
                {
                    Picture(image.Source, onScreen);
                }

                BackgroundStyleDescriptor background = element.StylesHandlers?.Background.Descriptor;

                if (background == null)
                {
                    continue;
                }

                List<BackgroundLayer> layers = background.Layers;

                for (int layer = 0; layer < layers.Count; layer++)
                {
                    if (!string.IsNullOrEmpty(layers[layer].ImageUrl))
                    {
                        Picture(layers[layer].ImageUrl, onScreen);
                    }
                }
            }
        }

        private void Picture(string url, bool onScreen)
        {
            if (onScreen)
            {
                _images.Keep(url);
            }
            else
            {
                _images.Wanted(url);
            }
        }

        internal void ComputeLayout(int width, int height)
        {
            KeepPicturesOnScreen();
            _images.Trim();
            DrainPosted();
            RaisePreferencesChanged();

            _deviceWidth = width;
            _deviceHeight = height;

            int logicalWidth = (int)(width / _scale);
            int logicalHeight = (int)(height / _scale);

            bool viewPortChanged = _viewPort.Width != logicalWidth || _viewPort.Height != logicalHeight;

            _viewPort.Width = logicalWidth;
            _viewPort.Height = logicalHeight;

            StyleRegistry styles = Styles ?? StyleRegistry.Default;

            if (SyncMedia(styles, logicalWidth, logicalHeight))
            {
                Root?.Invalidate();
            }

            if (Root == null || (!viewPortChanged && !Root.IsLayoutDirty))
            {
                LastLayoutRan = false;
                return;
            }

            if (viewPortChanged)
            {
                Root.InvalidateLayoutTree();
            }

            LastLayoutRan = true;

            if (viewPortChanged)
            {
                _damage.SetWhole();
            }

            _measureComputer.Measured = 0;
            _measureComputer.FontScale = _fontScale;
            _arrangeComputer.FontScale = _fontScale;
            _measureComputer.LinearText = FontSpec.LinearAt(_scale);
            _measureComputer.ReducedMotion = _reducedMotion;

            bool unsettled = false;

            for (int pass = 0; pass < CONTAINER_PASSES; pass++)
            {
                _sized.Clear();

                RenderComponents(Root, logicalWidth, logicalHeight);
                _styleComputer.Compute(Root, styles, logicalWidth, logicalHeight);
                _measureComputer.Measure(Root, logicalWidth, logicalHeight, true, true);

                bool containers = SyncContainers(styles);
                bool resized = SyncSized();

                unsettled = resized;

                if (!containers && !resized)
                {
                    break;
                }
            }

            if (unsettled)
            {
                _unsettled.Clear();

                for (int i = 0; i < _sized.Count; i++)
                {
                    if (_sized[i].IsLayoutDirty)
                    {
                        _unsettled.Add(_sized[i]);
                    }
                }

                if (_unsettled.Count > 0)
                {
                    Post(_settleLater ?? (_settleLater = SettleLater));
                }
            }

            _sized.Clear();

            LastMeasuredElements = _measureComputer.Measured;

            _arrangeComputer.Arrange(Root, 0, 0, logicalWidth, logicalHeight);

            bool anchored = KeepAnchors();

            if (RevealPending() || anchored)
            {
                _arrangeComputer.Arrange(Root, 0, 0, logicalWidth, logicalHeight);
            }

            _clippingComputer.Compute(Root, logicalWidth, logicalHeight);

            _showing.Clear();
            _wanting.Clear();
            _scrollers.Clear();
            DamageLayout(Root, null);
            TakeAnchors();

            Root.ClearLayoutDirty();

            RefreshInput();

            if (_framed.Count > 0 || _marquees.Count > 0)
            {
                SyncAnimationTicker();
            }

            SyncViewports();
        }

        private readonly List<RevealRequest> _reveals = new List<RevealRequest>();

        private struct RevealRequest
        {
            internal VisualElement Element;
            internal VisualElement Scope;
            internal string Name;
            internal bool AlignToTop;
        }

        internal void RequestReveal(VisualElement element, bool alignToTop)
        {
            _reveals.Add(new RevealRequest { Element = element, AlignToTop = alignToTop });
            Root?.InvalidateLayout();
        }

        internal void RequestReveal(VisualElement scope, string name, bool alignToTop)
        {
            _reveals.Add(new RevealRequest { Scope = scope, Name = name, AlignToTop = alignToTop });
            Root?.InvalidateLayout();
        }

        private bool RevealPending()
        {
            if (_reveals.Count == 0)
            {
                return false;
            }

            bool moved = false;

            foreach (RevealRequest request in _reveals)
            {
                VisualElement element = request.Element ?? (request.Scope ?? Root)?.FindByName(request.Name);

                if (element != null && IsInTree(element) && !element.IsHiddenInTree)
                {
                    moved |= ScrollNavigator.Reveal(element, request.AlignToTop);
                }
            }

            _reveals.Clear();

            return moved;
        }

        private static readonly (string Property, Func<VisualElementStylesHandlers, object> Handler, object Default)[] _inheritable =
        {
            (StyleIdentifier.COLOR, h => h.Color, VisualElementStylesHandlers.DefaultColor),
            (StyleIdentifier.FONT_FAMILY, h => h.FontFamily, VisualElementStylesHandlers.DefaultFontFamily),
            (StyleIdentifier.FONT_SIZE, h => h.FontSize, VisualElementStylesHandlers.DefaultFontSize),
            (StyleIdentifier.FONT_WEIGHT, h => h.FontWeight, VisualElementStylesHandlers.DefaultFontWeight),
            (StyleIdentifier.FONT_STYLE, h => h.FontStyle, VisualElementStylesHandlers.DefaultFontStyle),
            (StyleIdentifier.LINE_HEIGHT, h => h.LineHeight, VisualElementStylesHandlers.DefaultLineHeight),
            (StyleIdentifier.LETTER_SPACING, h => h.LetterSpacing, VisualElementStylesHandlers.DefaultLetterSpacing),
            (StyleIdentifier.POINTER_EVENTS, h => h.PointerEvents, VisualElementStylesHandlers.DefaultPointerEvents),
            (StyleIdentifier.CURSOR, h => h.Cursor, VisualElementStylesHandlers.DefaultCursor),
            (StyleIdentifier.TEXT_SHADOW, h => h.TextShadow, VisualElementStylesHandlers.DefaultTextShadow),
            (StyleIdentifier.TEXT_DECORATION, h => h.TextDecoration, VisualElementStylesHandlers.DefaultTextDecoration)
        };

        public StyleTrace ExplainStyles(VisualElement element)
        {
            StyleTrace trace = Explain(element);

            if (trace == null || element.StylesHandlers == null)
            {
                return trace;
            }

            foreach ((string property, Func<VisualElementStylesHandlers, object> handlerOf, object unset) in _inheritable)
            {
                if (trace.WinnerOf(property) != null)
                {
                    continue;
                }

                object handler = handlerOf(element.StylesHandlers);

                if (ReferenceEquals(handler, unset))
                {
                    continue;
                }
                VisualElement origin = null;

                for (VisualElement ancestor = InheritsFrom(element);
                    ancestor?.StylesHandlers != null && ReferenceEquals(handlerOf(ancestor.StylesHandlers), handler);
                    ancestor = InheritsFrom(ancestor))
                {
                    origin = ancestor;
                }

                if (origin == null)
                {
                    continue;
                }

                StyleTrace from = Explain(origin);

                trace.Inherit(property, origin, from?.WinnerOf(property));
            }

            return trace;
        }

        private static VisualElement InheritsFrom(VisualElement element)
        {
            VisualElement parent = element.Parent;

            while (element.InheritsFromRoot && parent?.Parent != null)
            {
                parent = parent.Parent;
            }

            return parent;
        }

        private StyleTrace Explain(VisualElement element)
        {
            if (element == null || Root == null)
            {
                return null;
            }

            var trace = new StyleTrace(element) { Tokens = (Styles ?? StyleRegistry.Default).Tokens };

            _styleComputer.Trace = trace;

            try
            {
                element.MustRefreshStyles = true;
                _styleComputer.Compute(Root, Styles ?? StyleRegistry.Default,
                    _viewPort.Width, _viewPort.Height);
            }
            finally
            {
                _styleComputer.Trace = null;
            }

            return trace;
        }

        private void RefreshInput()
        {
            _keyboardDispatcher.Refresh(TrackStates);
            _pointerDispatcher.Refresh(Root, TrackStates);
            SyncCursor();
        }

        private const int CONTAINER_PASSES = 4;

        private readonly List<VisualElement> _sized = new List<VisualElement>();
        private readonly List<VisualElement> _unsettled = new List<VisualElement>();
        private Action _settleLater;

        private void SettleLater()
        {
            for (int i = 0; i < _unsettled.Count; i++)
            {
                _unsettled[i].InvalidateLayout();
            }

            _unsettled.Clear();
        }

        private bool SyncSized()
        {
            bool changed = false;

            for (int i = 0; i < _sized.Count; i++)
            {
                VisualElement element = _sized[i];

                bool wanted = element.OnMeasured();

                if (wanted || element.ContentWidth != element.PrepassWidth || element.ContentHeight != element.PrepassHeight
                    || element.ScrollY != element.PrepassScrollY)
                {
                    element.InvalidateLayout();
                    changed = true;
                }
            }

            return changed;
        }

        private bool SyncContainers(StyleRegistry styles)
            => styles.HasContainerClasses && RefreshContainers(styles, Root);

        private static bool RefreshContainers(StyleRegistry styles, VisualElement element)
        {
            bool changed = false;

            if (element.IsQueryContainer)
            {
                long signature = styles.ContainerSignature(element.ContentWidth, element.ContentHeight);

                if (signature != element.ContainerSignature)
                {
                    element.ContainerSignature = signature;
                    element.Invalidate();
                    changed = true;
                }
            }

            foreach (VisualElement child in element.Children)
            {
                changed |= RefreshContainers(styles, child);
            }

            return changed;
        }

        private long _mediaSignature;
        private bool _mediaKnown;

        private bool SyncMedia(StyleRegistry styles, float width, float height)
        {
            if (!styles.HasMediaClasses)
            {
                return false;
            }

            long signature = styles.MediaSignature(width, height);

            if (_mediaKnown && signature == _mediaSignature)
            {
                return false;
            }

            bool changed = _mediaKnown;

            _mediaKnown = true;
            _mediaSignature = signature;

            return changed;
        }

        private void RenderComponents(VisualElement element, float width, float height)
        {
            element.Owner?.AttachIfPending();
            element.Owner?.RenderIfDirty();
            element.OnPrepass(width, height);

            if (element.PrepassFollowsSize)
            {
                element.PrepassWidth = element.ContentWidth;
                element.PrepassHeight = element.ContentHeight;
                element.PrepassScrollY = element.ScrollY;
                _sized.Add(element);
            }

            foreach (VisualElement child in element.Children)
            {
                RenderComponents(child, width, height);
            }
        }

        private readonly Dictionary<string, KeptScroll> _scrollMemory = new Dictionary<string, KeptScroll>();

        private struct KeptScroll
        {
            internal float X;
            internal float Y;
        }

        internal int RememberedScrolls => _scrollMemory.Count;

        internal void RememberScroll(VisualElement element)
        {
            string key = MemoryKeyOf(element);

            if (key == null)
            {
                return;
            }

            _scrollMemory[key] = new KeptScroll { X = element.ScrollToKeepX, Y = element.ScrollToKeep };
        }

        internal void RecallScroll(VisualElement element, bool topWhenUnknown = false)
        {
            if (string.IsNullOrEmpty(element.Name))
            {
                return;
            }

            if (element.ScrollMemoryPath == null || !topWhenUnknown)
            {
                element.ScrollMemoryPath = PathFromRoot(element);
            }

            string key = MemoryKeyOf(element);

            if (_scrollMemory.TryGetValue(key, out KeptScroll kept))
            {
                element.RestoreScroll(kept.X, kept.Y);
            }
            else if (topWhenUnknown)
            {
                element.RestoreScroll(0, 0);
            }
        }

        private static string MemoryKeyOf(VisualElement element)
        {
            if (element.ScrollMemoryPath == null)
            {
                return null;
            }

            return element.ScrollKey == null
                ? element.ScrollMemoryPath
                : element.ScrollMemoryPath + "\n" + element.ScrollKey;
        }

        private static string PathFromRoot(VisualElement element)
        {
            string path = null;

            for (VisualElement current = element; current != null; current = current.Parent)
            {
                if (string.IsNullOrEmpty(current.Name))
                {
                    continue;
                }

                path = path == null ? current.Name : current.Name + "/" + path;
            }

            return path;
        }

        internal VisualElement HitTest(float x, float y)
            => HitTester.HitTest(Root, ToLogical(x), ToLogical(y));

        public VisualElement PressedElement => _pointerDispatcher.Pressed;

        internal VisualElement HoveredElement => _pointerDispatcher.Hovered;
        internal VisualElement CapturedElement => _pointerDispatcher.Captured;

        internal void PointerCaptureLost()
        {
            _pointerDispatcher.ReleaseCapture();
            SyncCursor();
        }

        public void ElementDetached(VisualElement element)
        {
            DamagePainted(element);

            _pointerDispatcher.ElementDetached(element);
            _keyboardDispatcher.ElementDetached(element);
        }

        public Accessibility.AccessibleNode BuildAccessibilityTree()
            => Accessibility.AccessibilityTree.Build(Root, _keyboardDispatcher.Focused,
                AcceleratorModifier);

        public bool Perform(Accessibility.AccessibleNode node, Accessibility.AccessibleActions action,
            string value = null)
        {
            if (node?.Element == null || !node.Supports(action))
            {
                return false;
            }

            switch (action)
            {
                case Accessibility.AccessibleActions.Invoke:
                    Accessibility.IAccessibleInvoker invoker = Accessibility.AccessibilityTree.InvokerOf(node.Element);

                    if (invoker != null)
                    {
                        return invoker.Invoke(node.Element);
                    }

                    node.Element.PerformClick();
                    return true;

                case Accessibility.AccessibleActions.Focus:
                    Focus(node.Element);
                    return _keyboardDispatcher.Focused == node.Element;

                case Accessibility.AccessibleActions.SetValue:
                    if (!(node.Element is TextField field))
                    {
                        return false;
                    }

                    field.SelectAll();
                    field.Insert(value ?? string.Empty);
                    return true;

                case Accessibility.AccessibleActions.ScrollIntoView:
                    return ScrollNavigator.IntoView(node.Element);

                case Accessibility.AccessibleActions.Expand:
                case Accessibility.AccessibleActions.Collapse:
                    if (!(node.Element is Accessibility.IExpandable expandable))
                    {
                        return false;
                    }

                    expandable.SetExpanded(action == Accessibility.AccessibleActions.Expand);
                    return expandable.IsExpanded == (action == Accessibility.AccessibleActions.Expand);

                case Accessibility.AccessibleActions.Select:
                    node.Element.PerformClick();
                    return true;

                case Accessibility.AccessibleActions.AddToSelection:
                    return Accessibility.AccessibilityTree.MultipleSelectionOf(node.Element)?.AddToSelection(node.Element) == true;

                case Accessibility.AccessibleActions.RemoveFromSelection:
                    return Accessibility.AccessibilityTree.MultipleSelectionOf(node.Element)?.RemoveFromSelection(node.Element) == true;

                case Accessibility.AccessibleActions.SetRangeValue:
                    if (!(node.Element is Accessibility.IAccessibleRange range)
                        || !float.TryParse(value, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float wanted))
                    {
                        return false;
                    }

                    range.SetValue(wanted);
                    return true;

                case Accessibility.AccessibleActions.ShowMenu:
                    return ContextEventArgs.RequestAtCentre(node.Element);

                default:
                    return false;
            }
        }

        internal bool IsDirty => _visualDirty || (Root != null && Root.IsLayoutDirty);

        internal bool LastLayoutRan { get; private set; }

        internal int LastMeasuredElements { get; private set; }

        public bool PreservesFrame { get; set; } = true;

        public KeyModifiers AcceleratorModifier { get; set; } = KeyShortcut.DEFAULT_ACCELERATOR;

        private const float DAMAGE_PAD = 1f;

        private readonly DamageRegion _damage = new DamageRegion();
        private SKCanvas _lastCanvas;

        public void InvalidateVisual()
        {
            _visualDirty = true;
            _damage.SetWhole();
        }

        public void InvalidateVisual(VisualElement element)
        {
            _visualDirty = true;

            AddDamage(element);
        }

        private void DamageLayout(VisualElement element, VisualElement filtered, bool hidden = false)
        {
            if (element.HasFilter || element.HasBackdropFilter)
            {
                filtered = element;
            }

            hidden = element.IsHidden || (hidden && !element.IsOverlay);

            DamageElement(element, filtered, hidden);

            foreach (VisualElement child in element.Children)
            {
                DamageLayout(child, filtered, hidden);
            }

            if (!element.HasChrome)
            {
                return;
            }

            foreach (VisualElement chrome in element.Chrome)
            {
                DamageLayout(chrome, filtered, hidden);
            }
        }

        private void DamageElement(VisualElement element, VisualElement filtered, bool hidden)
        {
            bool repaint = element.NeedsRepaint;

            if (element.HasBackdropFilter && !element.IsHiddenInTree)
            {
                repaint = true;
            }

            element.NeedsRepaint = false;

            float left = 0;
            float top = 0;
            float right = 0;
            float bottom = 0;
            bool visible = false;

            DimensionalElement clip = element.Clip;

            if (element.StylesHandlers != null && clip != null && !clip.IsVoidOrInvalid && !hidden)
            {
                visible = PaintBounds(element, PaintMargin(element), out left, out top, out right, out bottom);
            }
            else if (repaint && element.StylesHandlers == null)
            {
                _damage.SetWhole();
            }

            bool moved = visible != element.Painted
                || (visible
                    && (left != element.PaintedLeft
                        || top != element.PaintedTop
                        || right != element.PaintedRight
                        || bottom != element.PaintedBottom));

            if (repaint || moved)
            {
                DamagePainted(element);

                if (visible)
                {
                    _damage.Add(left, top, right - left, bottom - top);
                }

                if (filtered != null && filtered != element && filtered.Painted)
                {
                    _damage.Add(filtered.PaintedLeft, filtered.PaintedTop,
                        filtered.PaintedRight - filtered.PaintedLeft,
                        filtered.PaintedBottom - filtered.PaintedTop);
                }
            }

            element.Painted = visible;
            element.PaintedLeft = left;
            element.PaintedTop = top;
            element.PaintedRight = right;
            element.PaintedBottom = bottom;

            if (ShowsPicture(element))
            {
                if (visible)
                {
                    _showing.Add(element);
                }

                _wanting.Add(element);
            }

            if (ScrollAnchor.Wants(element) && !element.IsHiddenInTree)
            {
                _scrollers.Add(element);
            }
        }

        private readonly List<VisualElement> _scrollers = new List<VisualElement>();
        private readonly List<ScrollAnchor> _anchors = new List<ScrollAnchor>();

        private bool KeepAnchors()
        {
            bool moved = false;

            for (int i = 0; i < _anchors.Count; i++)
            {
                ScrollAnchor anchor = _anchors[i];
                float drift = anchor.Drift();

                if (drift == 0)
                {
                    continue;
                }

                VisualElement scroller = anchor.Scroller;
                float wanted = Math.Max(0, Math.Min(scroller.MaxScrollY, scroller.ScrollY + drift));

                if (wanted == scroller.ScrollY)
                {
                    continue;
                }

                scroller.AnchorScroll(wanted);
                _measureComputer.MeasureScrollbars(scroller, true);
                moved = true;
            }

            return moved;
        }

        private void TakeAnchors()
        {
            _anchors.Clear();

            for (int i = 0; i < _scrollers.Count; i++)
            {
                _anchors.Add(ScrollAnchor.Take(_scrollers[i]));
            }

            _scrollers.Clear();
        }

        private void DamagePainted(VisualElement element)
        {
            if (element == null || !element.Painted)
            {
                return;
            }

            _damage.Add(element.PaintedLeft, element.PaintedTop,
                element.PaintedRight - element.PaintedLeft,
                element.PaintedBottom - element.PaintedTop);

            element.Painted = false;
        }

        private void AddDamage(VisualElement element, float extra = 0)
        {
            if (element == null || element.StylesHandlers == null || element.Clip == null)
            {
                _damage.SetWhole();
                return;
            }

            if (element.Clip.IsVoidOrInvalid)
            {
                return;
            }

            if (PaintBounds(element, PaintMargin(element) + extra,
                out float left, out float top, out float right, out float bottom))
            {
                _damage.Add(left, top, right - left, bottom - top);
            }
        }

        private void DamageAnimated(VisualElement element)
        {
            if (element.InTransformedTree && element.StylesHandlers != null && element.Clip != null)
            {
                DamageMoved(element);
            }

            AddDamage(element);
        }

        private void DamageMoved(VisualElement element)
        {
            if (element.StylesHandlers == null || element.Clip == null)
            {
                return;
            }

            float left = 0;
            float top = 0;
            float right = 0;
            float bottom = 0;
            bool visible = !element.Clip.IsVoidOrInvalid
                && PaintBounds(element, PaintMargin(element), out left, out top, out right, out bottom);

            if (visible != element.Painted
                || (visible
                    && (left != element.PaintedLeft
                        || top != element.PaintedTop
                        || right != element.PaintedRight
                        || bottom != element.PaintedBottom)))
            {
                DamagePainted(element);

                if (visible)
                {
                    _damage.Add(left, top, right - left, bottom - top);
                }

                element.Painted = visible;
                element.PaintedLeft = left;
                element.PaintedTop = top;
                element.PaintedRight = right;
                element.PaintedBottom = bottom;
            }

            foreach (VisualElement child in element.Children)
            {
                DamageMoved(child);
            }

            if (!element.HasChrome)
            {
                return;
            }

            foreach (VisualElement chrome in element.Chrome)
            {
                DamageMoved(chrome);
            }
        }

        private static bool PaintBounds(VisualElement element, float margin,
            out float left, out float top, out float right, out float bottom)
        {
            DimensionalElement clip = element.Clip;

            left = clip.X - margin;
            top = clip.Y - margin;
            right = clip.X + clip.ActualWidth + margin;
            bottom = clip.Y + clip.ActualHeight + margin;

            if (!element.InTransformedTree)
            {
                if (element.IsOverlay)
                {
                    left = Math.Max(left, element.X - margin);
                    top = Math.Max(top, element.Y - margin);
                    right = Math.Min(right, element.X + element.ActualWidth + margin);
                    bottom = Math.Min(bottom, element.Y + element.ActualHeight + margin);
                }

                return left < right && top < bottom;
            }

            Matrix2D matrix = Matrix2D.Identity;

            for (VisualElement ancestor = element; ancestor != null; ancestor = ancestor.Parent)
            {
                if (ancestor.HasTransform)
                {
                    matrix = Matrix2D.Concat(Transforms.Of(ancestor), matrix);
                }

                if (ancestor.IsOverlay)
                {
                    break;
                }
            }

            float x0 = element.X - margin;
            float y0 = element.Y - margin;
            float x1 = element.X + element.ActualWidth + margin;
            float y1 = element.Y + element.ActualHeight + margin;

            matrix.Map(x0, y0, out float ax, out float ay);
            matrix.Map(x1, y0, out float bx, out float by);
            matrix.Map(x1, y1, out float cx, out float cy);
            matrix.Map(x0, y1, out float dx, out float dy);

            left = Math.Max(left, Math.Min(Math.Min(ax, bx), Math.Min(cx, dx)));
            top = Math.Max(top, Math.Min(Math.Min(ay, by), Math.Min(cy, dy)));
            right = Math.Min(right, Math.Max(Math.Max(ax, bx), Math.Max(cx, dx)));
            bottom = Math.Min(bottom, Math.Max(Math.Max(ay, by), Math.Max(cy, dy)));

            return left < right && top < bottom;
        }

        private static float PaintMargin(VisualElement element)
        {
            float margin = element.BorderOutsideLeft;

            margin = Math.Max(margin, element.BorderOutsideTop);
            margin = Math.Max(margin, element.BorderOutsideRight);
            margin = Math.Max(margin, element.BorderOutsideBottom);

            margin = Math.Max(margin, ShadowMargin(element.StylesHandlers.BoxShadow.Descriptor));
            margin = Math.Max(margin, ShadowMargin(element.StylesHandlers.TextShadow.Descriptor));

            if (element.HasFilter)
            {
                margin = Math.Max(margin, element.StylesHandlers.Filter.Chain?.Margin ?? 0);
            }

            return margin;
        }

        private static float ShadowMargin(ShadowStyleDescriptor descriptor)
        {
            if (descriptor == null || !descriptor.IsDeclared)
            {
                return 0;
            }

            float margin = 0;

            foreach (Shadow shadow in descriptor.Shadows)
            {
                float reach = shadow.Blur + shadow.Spread;

                margin = Math.Max(margin, Math.Abs(shadow.OffsetX) + reach);
                margin = Math.Max(margin, Math.Abs(shadow.OffsetY) + reach);
            }

            return margin;
        }

        private readonly List<VisualElement> _animating = new List<VisualElement>();
        private readonly List<VisualElement> _ticking = new List<VisualElement>();
        private IDisposable _animationTicker;

        internal int AnimatingCount => _animating.Count;

        public bool SpatialNavigation
        {
            get => _keyboardDispatcher.Spatial;
            set => _keyboardDispatcher.Spatial = value;
        }

        private bool _presentable = true;

        public bool Presentable
        {
            get => _presentable;
            set
            {
                if (_presentable == value)
                {
                    return;
                }

                _presentable = value;

                SyncAnimationTicker();

                if (value)
                {
                    InvalidateVisual();
                }
            }
        }

        private bool _reducedMotion;

        public bool ReducedMotion
        {
            get => _reducedMotion;
            set
            {
                if (_reducedMotion == value)
                {
                    return;
                }

                _reducedMotion = value;
                _preferencesChanged = true;

                for (int index = 0; index < _marquees.Count; index++)
                {
                    Marquee.Rest(_marquees[index]);
                    _marquees[index].InvalidateLayout();
                }

                if (!value)
                {
                    SyncAnimationTicker();
                    return;
                }

                for (int index = 0; index < _animating.Count; index++)
                {
                    _animating[index].Animations.Finish();
                }

                _animating.Clear();
                SyncAnimationTicker();
                InvalidateVisual();
            }
        }

        private bool _preferencesChanged;

        public event EventHandler PreferencesChanged;

        private void RaisePreferencesChanged()
        {
            if (!_preferencesChanged)
            {
                return;
            }

            _preferencesChanged = false;
            PreferencesChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool _highContrast;

        public bool HighContrast
        {
            get => _highContrast;
            set
            {
                if (_highContrast == value)
                {
                    return;
                }

                _highContrast = value;
                _preferencesChanged = true;
                Root?.Invalidate();
            }
        }

        private SystemPalette _systemColors;

        public SystemPalette SystemColors
        {
            get => _systemColors;
            set
            {
                if (_systemColors == value || (value != null && value.SameAs(_systemColors)))
                {
                    return;
                }

                _systemColors = value;
                _preferencesChanged = true;
                value?.Publish(Styles?.Tokens);
                Root?.Invalidate();
            }
        }

        public void StartAnimating(VisualElement element)
        {
            if (element == null)
            {
                return;
            }

            if (_scheduler == null || _reducedMotion)
            {
                element.Animations.Finish();
                return;
            }

            if (!_animating.Contains(element))
            {
                _animating.Add(element);
            }

            SyncAnimationTicker();
        }

        public void StopAnimating(VisualElement element)
        {
            if (element == null || !_animating.Remove(element))
            {
                return;
            }

            SyncAnimationTicker();
        }

        private readonly List<VideoViewport> _viewports = new List<VideoViewport>();

        internal void Track(VideoViewport viewport)
        {
            if (!_viewports.Contains(viewport))
            {
                _viewports.Add(viewport);
            }
        }

        internal void StopTracking(VideoViewport viewport) => _viewports.Remove(viewport);

        private void SyncViewports()
        {
            for (int index = _viewports.Count - 1; index >= 0; index--)
            {
                if (index < _viewports.Count)
                {
                    _viewports[index].SyncPlacement(_scale);
                }
            }
        }

        private readonly List<DrawingElement> _framed = new List<DrawingElement>();
        private readonly List<DrawingElement> _framing = new List<DrawingElement>();

        internal int FramedCount => _framed.Count;

        internal void StartFrames(DrawingElement element)
        {
            if (!_framed.Contains(element))
            {
                _framed.Add(element);
            }

            SyncAnimationTicker();
        }

        internal void StopFrames(DrawingElement element)
        {
            if (_framed.Remove(element))
            {
                SyncAnimationTicker();
            }
        }

        private bool AnyFramedCanBeSeen()
        {
            for (int index = 0; index < _framed.Count; index++)
            {
                if (_framed[index].Host == this && _framed[index].CanBeSeen())
                {
                    return true;
                }
            }

            return false;
        }

        private void TickFrames()
        {
            if (_reducedMotion)
            {
                return;
            }

            _framing.Clear();
            _framing.AddRange(_framed);

            for (int index = 0; index < _framing.Count; index++)
            {
                DrawingElement element = _framing[index];

                if (element.Host != this)
                {
                    _framed.Remove(element);
                    continue;
                }

                if (!element.CanBeSeen())
                {
                    continue;
                }

                element.RaiseFrame();

                _visualDirty = true;

                AddDamage(element);
            }
        }

        private readonly List<VisualElement> _marquees = new List<VisualElement>();
        private readonly List<VisualElement> _scrolling = new List<VisualElement>();

        internal int MarqueeCount => _marquees.Count;

        internal void SyncMarquee(VisualElement element)
        {
            if (element.MarqueeWanted && element.Host == this)
            {
                if (!_marquees.Contains(element))
                {
                    _marquees.Add(element);
                }
            }
            else
            {
                _marquees.Remove(element);
            }

            SyncAnimationTicker();
        }

        private static bool CanBeSeen(VisualElement element)
        {
            if (element.Clip != null && element.Clip.IsVoidOrInvalid)
            {
                return false;
            }

            for (VisualElement ancestor = element; ancestor != null; ancestor = ancestor.Parent)
            {
                if (ancestor.IsHidden)
                {
                    return false;
                }
            }

            return true;
        }

        private bool Moves(VisualElement element)
            => element.Host == this && element.MarqueeWanted && CanBeSeen(element) && Marquee.Overflows(element);

        private bool AnyMarqueeMoves()
        {
            for (int index = 0; index < _marquees.Count; index++)
            {
                if (Moves(_marquees[index]))
                {
                    return true;
                }
            }

            return false;
        }

        private void TickMarquees()
        {
            if (_reducedMotion || _marquees.Count == 0)
            {
                return;
            }

            _scrolling.Clear();
            _scrolling.AddRange(_marquees);

            for (int index = 0; index < _scrolling.Count; index++)
            {
                VisualElement element = _scrolling[index];

                if (element.Host != this || !element.MarqueeWanted)
                {
                    _marquees.Remove(element);
                    continue;
                }

                bool moved = Moves(element) ? Marquee.Advance(element) : Marquee.Rest(element);

                if (!moved)
                {
                    continue;
                }

                _visualDirty = true;

                AddDamage(element);
            }
        }

        private void SyncAnimationTicker()
        {
            bool framing = !_reducedMotion && (AnyFramedCanBeSeen() || AnyMarqueeMoves());

            if (_scheduler == null || (_animating.Count == 0 && !framing) || !_presentable)
            {
                StopAnimationTicker();
                return;
            }

            if (_animationTicker != null)
            {
                return;
            }

            if (_scheduler is IFrameScheduler frames)
            {
                _frameOrigin = -1;
                _animationTicker = frames.ScheduleFrames(OnDisplayFrame);
                return;
            }

            _animationTicker = _scheduler.Schedule(ElementAnimations.TICK, true, TickAnimations);
        }

        private const long TICK_NANOS = ElementAnimations.TICK * 1_000_000L;
        private const int MAX_TICKS_PER_FRAME = 4;
        private const int MAX_TICKS_WHEN_SLOW = 1000 / ElementAnimations.TICK;

        private long _frameOrigin = -1;
        private long _ticksDone;
        private bool _lastFrameLate;

        private void OnDisplayFrame(long frameNanos)
        {
            long due = _frameOrigin < 0 ? 1 : (frameNanos - _frameOrigin) / TICK_NANOS + 1;
            long steps = due - _ticksDone;
            bool late = _frameOrigin >= 0 && steps > MAX_TICKS_PER_FRAME;
            int allowed = _lastFrameLate ? MAX_TICKS_WHEN_SLOW : MAX_TICKS_PER_FRAME;

            _lastFrameLate = late;

            if (_frameOrigin < 0 || steps > allowed || steps < 0)
            {
                _frameOrigin = frameNanos;
                _ticksDone = 0;
                steps = 1;
            }

            for (long step = 0; step < steps && _animationTicker != null; step++)
            {
                _ticksDone++;
                TickAnimations();
            }
        }

        private void StopAnimationTicker()
        {
            _animationTicker?.Dispose();
            _animationTicker = null;
        }

        private void TickAnimations()
        {
            _ticking.Clear();
            _ticking.AddRange(_animating);

            for (int index = 0; index < _ticking.Count; index++)
            {
                VisualElement element = _ticking[index];

                if (!element.HasAnimations || element.Host != this)
                {
                    _animating.Remove(element);
                    continue;
                }

                if (!element.Animations.Tick())
                {
                    _animating.Remove(element);
                }
            }

            for (int index = 0; index < _ticking.Count; index++)
            {
                VisualElement element = _ticking[index];

                if (!element.HasAnimations || !element.Animations.CanBeSeen())
                {
                    continue;
                }

                _visualDirty = true;

                DamageAnimated(element);
            }

            TickFrames();
            TickMarquees();
            SyncAnimationTicker();
        }

        private IScheduler _scheduler;
        private IClipboard _clipboard;

        public IFilePicker Files { get; set; }

        public IClipboard Clipboard
        {
            get => _clipboard;
            set => _clipboard = value;
        }

        internal long ImageBytes => _images.Bytes;

        internal int ImagesPending => _images.Pending;

        internal Rendering.ImageStatus ImageStatusOf(string source) => _images.StatusOf(source);

        internal long TextBlobBytes => _rendererContext.Blobs.Bytes;

        internal int TextBlobCount => _rendererContext.Blobs.Count;

        internal bool HoldsTextBlob(string text) => _rendererContext.Blobs.Holds(text);

        public long TextBlobCacheBudget
        {
            get => _rendererContext.Blobs.Budget;
            set => _rendererContext.Blobs.Budget = value;
        }

        public long ImageCacheBudget
        {
            get => _images.Budget;
            set => _images.Budget = value;
        }

        public void ReleaseCaches()
        {
            _images.Clear();
            _rendererContext.Blobs.Clear();

            SKGraphics.PurgeResourceCache();
            SKGraphics.PurgeFontCache();

            Root?.InvalidateLayoutTree();
        }

        public IImageSource ImageSource
        {
            get => _images.Source;
            set
            {
                if (_images.Source == value)
                {
                    return;
                }

                _images.Source = value;
                Root?.InvalidateLayoutTree();
            }
        }

        public IWindowControl Window { get; set; }

        private Connectivity _connectivity;

        public Connectivity Connectivity
        {
            get
            {
                if (_connectivity == null)
                {
                    INetworkWatch network = Network;

                    if (network == null)
                    {
                        _connectivity = new Connectivity(Post, SystemNetwork.IsAvailable);
                        SystemNetwork.Watch(_connectivity);
                    }
                    else
                    {
                        _connectivity = new Connectivity(Post, network.IsOnline);
                        network.Watch(_connectivity);
                    }
                }

                return _connectivity;
            }
            internal set => _connectivity = value;
        }

        internal INetworkWatch Network { get; set; }

        internal bool IsWindowCaptionAt(float deviceX, float deviceY)
            => WindowAreaAt(deviceX, deviceY) == WindowArea.Caption;

        internal WindowArea WindowAreaAt(float deviceX, float deviceY)
        {
            for (VisualElement element = HitTest(deviceX, deviceY); element != null; element = element.Parent)
            {
                if (element.MaximizeButton)
                {
                    return element.IsEnabled ? WindowArea.Maximize : WindowArea.Client;
                }

                if (element.WindowDrag)
                {
                    return WindowArea.Caption;
                }

                if (element.TakesPointer)
                {
                    return WindowArea.Client;
                }
            }

            return WindowArea.Client;
        }

        public IScheduler Scheduler
        {
            get => _scheduler;
            set
            {
                if (_scheduler == value)
                {
                    return;
                }

                StopAnimationTicker();

                _scheduler = value;
                _pointerDispatcher.Scheduler = value;

                SyncAnimationTicker();
            }
        }

        private Action<CursorKind, CursorImage> _cursorSetter;
        private CursorKind _cursor = CursorKind.Default;
        private CursorImage _cursorImage;
        private bool _inspector;
        private bool _inspectorPinning;
        private VisualElement _inspected;

        internal Action<CursorKind, CursorImage> CursorSetter
        {
            set
            {
                _cursorSetter = value;
                _cursor = CursorKind.Unset;
                _cursorImage = null;
                SyncCursor();
            }
        }

        internal CursorKind Cursor => _cursor;

        internal CursorImage CursorPicture => _cursorImage;

        private void SyncCursor()
        {
            VisualElement target = _pointerDispatcher.Captured ?? _pointerDispatcher.Hovered;
            CursorImage image = null;
            CursorKind resolved = _pointerDispatcher.Carrying
                ? _pointerDispatcher.CarriedCanLand ? CursorKind.Drop : CursorKind.NoDrop
                : CursorAt(target, out image);

            if (resolved == _cursor && ReferenceEquals(image, _cursorImage))
            {
                return;
            }

            _cursor = resolved;
            _cursorImage = image;
            _cursorSetter?.Invoke(resolved, image);
        }

        private CursorKind CursorAt(VisualElement element, out CursorImage image, bool borrow = true)
        {
            image = null;

            CursorStyleDescriptor descriptor = element?.StylesHandlers?.Cursor?.Descriptor;
            CursorKind resolved = descriptor?.Value ?? CursorKind.Unset;

            if (resolved == CursorKind.Unset && borrow)
            {
                VisualElement target = VisualElement.CaptionTargetOf(element);

                if (target != null)
                {
                    return CursorAt(target, out image, false);
                }
            }

            if (resolved != CursorKind.Image)
            {
                return resolved == CursorKind.Unset ? CursorKind.Default : resolved;
            }

            SKBitmap bitmap = _images.Get(descriptor.Image);

            if (bitmap == null)
            {
                return CursorKind.Default;
            }

            image = Picture(descriptor, bitmap);

            return CursorKind.Image;
        }

        private CursorImage Picture(CursorStyleDescriptor descriptor, SKBitmap bitmap)
        {
            int hotspotX = Hotspot(descriptor.HotspotX, bitmap.Width);
            int hotspotY = Hotspot(descriptor.HotspotY, bitmap.Height);
            CursorImage current = _cursorImage;

            if (current != null
                && current.Bitmap == bitmap
                && current.Name == descriptor.Image
                && current.HotspotX == hotspotX
                && current.HotspotY == hotspotY)
            {
                return current;
            }

            return new CursorImage(descriptor.Image, bitmap, hotspotX, hotspotY);
        }

        private static int Hotspot(int value, int size)
        {
            if (value < 0)
            {
                return 0;
            }

            return value >= size ? size - 1 : value;
        }

        public bool AcceptsDrops => Root != null && Root.HasDropTargets;

        internal void PointerDrop(float x, float y, object data)
        {
            _pointerDispatcher.Drop(Root, x / _scale, y / _scale, data, TrackStates);
        }

        internal bool PointerDragOver(float x, float y, object data)
            => _pointerDispatcher.DragOver(Root, x / _scale, y / _scale, data, TrackStates);

        internal void PointerDragLeave() => _pointerDispatcher.DragLeave();

        internal void PointerLeaveSurface()
        {
            VisualElement before = _pointerDispatcher.Hovered;

            _pointerDispatcher.LeaveSurface(TrackStates);
            SyncCursor();
            DamageInspector(before);
        }

        private const float FOCUS_RING = 2f;

        private static readonly Pen _focusOuter = new Pen(new Color("#FFFFFFFF"), FOCUS_RING * 2, true);
        private static readonly Pen _focusInner = new Pen(new Color("#FF101010"), FOCUS_RING, true);

        private void RenderFocusRing()
        {
            VisualElement focused = _keyboardDispatcher.Focused;

            if (focused == null
                || !_keyboardDispatcher.FocusVisible
                || (Styles ?? StyleRegistry.Default).HasFocusClasses
                || focused.StylesHandlers == null
                || focused.Clip == null
                || focused.Clip.IsVoidOrInvalid)
            {
                return;
            }

            CornerRadiusStyleDescriptor radius = focused.StylesHandlers.CornerRadius.Descriptor;

            _rendererContext.DrawRoundRectangle(focused.X, focused.Y,
                focused.ActualWidth, focused.ActualHeight, radius, _focusOuter, BorderType.Outer);

            _rendererContext.DrawRoundRectangle(focused.X, focused.Y,
                focused.ActualWidth, focused.ActualHeight, radius, _focusInner, BorderType.Outer);
        }

        public bool Inspector
        {
            get => _inspector;

            set
            {
                if (_inspector == value)
                {
                    return;
                }

                _inspector = value;
                InvalidateVisual();
            }
        }

        public InspectorHit Inspect(float x, float y) => Inspect(HitTest(x, y));

        public InspectorHit Inspect(VisualElement element)
        {
            if (!IsInTree(element))
            {
                return null;
            }

            int depth = 0;

            for (VisualElement walked = element.Parent; walked != null; walked = walked.Parent)
            {
                depth++;
            }

            return new InspectorHit(element, ExplainStyles(element), depth);
        }

        public VisualElement InspectedElement
        {
            get => IsInTree(_inspected) ? _inspected : null;

            set
            {
                if (_inspected == value)
                {
                    return;
                }

                _inspected = value;

                if (_inspector)
                {
                    InvalidateVisual();
                }
            }
        }

        private VisualElement InspectorTarget => InspectedElement ?? _pointerDispatcher.Hovered;

        private bool IsInTree(VisualElement element)
        {
            if (element == null || Root == null)
            {
                return false;
            }

            VisualElement top = element;

            while (top.Parent != null)
            {
                top = top.Parent;
            }

            return top == Root;
        }

        private bool SteerInspector(Key key, KeyModifiers modifiers)
        {
            VisualElement pinned = InspectedElement;

            if (!_inspector || pinned == null || modifiers != KeyModifiers.None)
            {
                return false;
            }

            switch (key)
            {
                case Key.Escape:
                    InspectedElement = null;
                    return true;

                case Key.Up:
                    InspectedElement = pinned.Parent ?? pinned;
                    return true;

                case Key.Down:
                    InspectedElement = pinned.Children.Count > 0 ? pinned.Children[0] : pinned;
                    return true;

                case Key.Left:
                case Key.Right:
                    InspectedElement = SiblingOf(pinned, key == Key.Right ? 1 : -1);
                    return true;

                default:
                    return false;
            }
        }

        private static VisualElement SiblingOf(VisualElement element, int step)
        {
            VisualElement parent = element.Parent;

            if (parent == null)
            {
                return element;
            }

            int index = parent.Children.IndexOf(element) + step;

            return index >= 0 && index < parent.Children.Count ? parent.Children[index] : element;
        }

        private bool PinsInspector(PointerButton button, KeyModifiers modifiers)
        {
            KeyModifiers pin = AcceleratorModifier | KeyModifiers.Shift;

            return _inspector && button == PointerButton.Left && (modifiers & pin) == pin;
        }

        public VisualElement FocusedElement => _keyboardDispatcher.Focused;

        public void Focus(VisualElement element) => Focus(element, true);

        public void Focus(VisualElement element, bool reveal)
        {
            VisualElement before = _keyboardDispatcher.Focused;

            _keyboardDispatcher.Focus(element, TrackStates);

            if (reveal)
            {
                RevealFocus(before);
            }

            DamageFocusChange(before);
        }

        internal void MoveFocus(bool backwards)
        {
            VisualElement before = _keyboardDispatcher.Focused;

            _keyboardDispatcher.MoveFocus(Root, backwards, TrackStates);

            RevealFocus(before);
            DamageFocusChange(before);
        }

        private void RevealFocus(VisualElement before)
        {
            VisualElement focused = _keyboardDispatcher.Focused;

            if (focused == null || focused == before)
            {
                return;
            }

            if (Root != null && Root.IsLayoutDirty)
            {
                RequestReveal(focused, false);
                return;
            }

            ScrollNavigator.Reveal(focused, false);
        }

        internal bool KeyDown(Key key, KeyModifiers modifiers, bool? isRepeat = null)
        {
            if (SteerInspector(key, modifiers))
            {
                return true;
            }

            VisualElement before = _keyboardDispatcher.Focused;
            bool wasVisible = _keyboardDispatcher.FocusVisible;

            _keyboardDispatcher.Typed(key, TrackStates);

            if (!wasVisible && _keyboardDispatcher.FocusVisible && before != null)
            {
                _visualDirty = true;
                AddDamage(before, FOCUS_RING * 2);
            }

            bool handled = _keyboardDispatcher.KeyDown(Root, key, modifiers, TrackStates, isRepeat,
                AcceleratorModifier);

            RevealFocus(before);
            DamageFocusChange(before);

            return handled;
        }

        private void DamageFocusChange(VisualElement before)
        {
            VisualElement after = _keyboardDispatcher.Focused;

            if (before == after)
            {
                return;
            }

            _visualDirty = true;

            if (before != null)
            {
                AddDamage(before, FOCUS_RING * 2);
            }

            if (after != null)
            {
                AddDamage(after, FOCUS_RING * 2);
            }
        }

        internal void KeyUp(Key key, KeyModifiers modifiers)
            => _keyboardDispatcher.KeyUp(Root, key, modifiers, TrackStates);

        internal void TextInput(string text)
            => _keyboardDispatcher.TextInput(Root, text, TrackStates);

        internal void Composition(string text, int caret)
            => Composing?.SetComposition(text, caret);

        internal void CommitComposition(string text)
            => Composing?.CommitComposition(text);

        internal void FinishComposition()
            => Composing?.CommitComposition();

        internal void CancelComposition()
            => Composing?.CancelComposition();

        private TextField Composing => _keyboardDispatcher.Focused as TextField;

        private bool TrackStates => (Styles ?? StyleRegistry.Default).HasStateClasses;

        private float ToLogical(float deviceValue) => deviceValue / _scale;

        internal void PointerMove(float x, float y, PointerKind kind = PointerKind.Mouse,
            int pointerId = 0)
        {
            VisualElement before = _pointerDispatcher.Hovered;

            _pointerDispatcher.Move(Root, ToLogical(x), ToLogical(y), TrackStates, kind, pointerId);
            SyncCursor();
            DamageInspector(before);
        }

        private void DamageInspector(VisualElement before)
        {
            if (!_inspector || before == _pointerDispatcher.Hovered || InspectedElement != null)
            {
                return;
            }

            InvalidateVisual();
        }

        internal void PointerDown(float x, float y, PointerButton button,
            PointerKind kind = PointerKind.Mouse, int pointerId = 0, KeyModifiers modifiers = KeyModifiers.None)
        {
            bool primary = _pointerDispatcher.PointerCount == 0;

            if (primary && PinsInspector(button, modifiers))
            {
                InspectedElement = HitTest(x, y);
                _inspectorPinning = true;

                return;
            }

            _keyboardDispatcher.Pointed();

            VisualElement focusedBefore = FocusedElement;

            _pointerDispatcher.Down(Root, ToLogical(x), ToLogical(y), button, TrackStates, kind, pointerId, modifiers);

            if (primary && FocusedElement == focusedBefore)
            {
                _keyboardDispatcher.FocusFromPointer(_pointerDispatcher.Pressed, TrackStates);
            }

            SyncCursor();
        }

        internal void PointerUp(float x, float y, PointerButton button,
            PointerKind kind = PointerKind.Mouse, int pointerId = 0, KeyModifiers modifiers = KeyModifiers.None)
        {
            if (_inspectorPinning)
            {
                _inspectorPinning = false;

                return;
            }

            _pointerDispatcher.Up(Root, ToLogical(x), ToLogical(y), button, TrackStates, kind, pointerId, modifiers);
            SyncCursor();
        }

        internal ITimeSource TimeSource
        {
            set => _pointerDispatcher.TimeSource = value;
        }

        internal ITextMeasurer TextMeasurer
        {
            set
            {
                _measureComputer = new MeasureComputer(value, _images);
                Root?.Invalidate();
            }
        }

        internal void PointerWheel(float x, float y, float deltaX, float deltaY,
            KeyModifiers modifiers = KeyModifiers.None)
            => _pointerDispatcher.Wheel(Root, ToLogical(x), ToLogical(y), deltaX, deltaY, modifiers);

        internal void PointerWheelFling(float notchesPerSecondX, float notchesPerSecondY)
            => _pointerDispatcher.WheelFling(notchesPerSecondX, notchesPerSecondY);

        internal void Render(SKCanvas canvas)
        {
            _visualDirty = false;
            _rendererContext.BeginFrame(canvas, _scale, Styles?.Tokens, _fontScale);

            if (PreservesFrame && _damage.IsEmpty && ReferenceEquals(canvas, _lastCanvas))
            {
                PaintedCount = 0;
                _rendererContext.EndFrame();

                return;
            }

            _lastCanvas = canvas;

            bool clipped = PreservesFrame && !_damage.IsWhole && !_damage.IsEmpty;

            if (clipped)
            {
                float pad = DAMAGE_PAD / Math.Min(1f, _scale);

                _rendererContext.PushDamageClip(_damage, pad);
                RecordPainted(pad);
            }
            else
            {
                PaintedCount = PAINTED_WHOLE;
            }

            _rendererContext.Clear(_clearColor);

            if (Root != null)
            {
                _renderer.Render(Root, _rendererContext, _viewPort);
                RenderFocusRing();

                if (_inspector)
                {
                    InspectorRenderer.Render(_rendererContext, InspectorTarget, InspectedElement != null);
                }
            }

            if (clipped)
            {
                _rendererContext.PopClip();
            }

            _damage.Reset();

            _rendererContext.EndFrame();
        }

        internal const int PAINTED_WHOLE = -1;

        private readonly int[] _painted = new int[DamageRegion.MAX_RECTS * 4];

        internal int PaintedCount { get; private set; } = PAINTED_WHOLE;

        internal void PaintedRect(int index, out int left, out int top, out int right, out int bottom)
        {
            left = _painted[index * 4];
            top = _painted[index * 4 + 1];
            right = _painted[index * 4 + 2];
            bottom = _painted[index * 4 + 3];
        }

        private void RecordPainted(float pad)
        {
            int count = _damage.Count;

            for (int index = 0; index < count; index++)
            {
                _damage.RectAt(index, out float left, out float top, out float right, out float bottom);

                _painted[index * 4] = (int)Math.Floor(Math.Floor(left - pad) * _scale) - 1;
                _painted[index * 4 + 1] = (int)Math.Floor(Math.Floor(top - pad) * _scale) - 1;
                _painted[index * 4 + 2] = (int)Math.Ceiling(Math.Ceiling(right + pad) * _scale) + 1;
                _painted[index * 4 + 3] = (int)Math.Ceiling(Math.Ceiling(bottom + pad) * _scale) + 1;
            }

            PaintedCount = count;
        }

        internal VisualElement DragGhost => _pointerDispatcher.DragGhost;

        internal VisualElement SnapshotOf(VisualElement element)
        {
            if (element == null || element.StylesHandlers == null || !IsInTree(element)
                || element.ActualWidth <= 0 || element.ActualHeight <= 0)
            {
                return null;
            }

            float width = element.ActualWidth;
            float height = element.ActualHeight;

            using (var recorder = new SKPictureRecorder())
            {
                SKCanvas canvas = recorder.BeginRecording(new SKRect(0, 0, width * _scale, height * _scale));

                _rendererContext.BeginFrame(canvas, _scale, Styles?.Tokens, _fontScale);

                try
                {
                    canvas.Translate(-element.X, -element.Y);
                    _renderer.Render(element, _rendererContext, _viewPort);
                }
                finally
                {
                    _rendererContext.EndFrame();
                }

                return new DragSnapshot(recorder.EndRecording(), _scale, width, height);
            }
        }

        internal SKBitmap RenderToBitmap()
        {
            try
            {
                SKBitmap bitmap = new SKBitmap(_deviceWidth, _deviceHeight);
                _damage.SetWhole();

                using (var canvas = new SKCanvas(bitmap))
                {
                    Render(canvas);
                }

                return bitmap;
            }
            catch
            {
                return null;
            }
        }
    }
}
