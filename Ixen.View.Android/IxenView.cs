using Android.Content;
using Android.OS;
using Android.Runtime;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Views.Accessibility;
using Android.Views.InputMethods;
using Android.Widget;
using Ixen.Core;
using Ixen.Core.Components;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Platform;
using SkiaSharp;
using SkiaSharp.Views.Android;

namespace Ixen.View.Android
{
    public class IxenView : FrameLayout
    {
        private SKCanvasView _skCanvasView;
        private IxenHost _host;

        public IxenView(Context context)
            : base(context)
        {
            Init();
        }

        public IxenView(Context context, IAttributeSet attrs)
            : base(context, attrs)
        {
            Init();
        }

        public IxenView(Context context, IAttributeSet attrs, int defStyleAttr)
            : base(context, attrs, defStyleAttr)
        {
            Init();
        }

        protected IxenView(nint javaReference, JniHandleOwnership transfer)
            : base(javaReference, transfer)
        {
            Init();
        }

        private bool _softKeyboardShown;
        private bool _backHandled;
        private bool _backPending;
        private bool _mediaHandled;
        private BackGesture _backGesture;
        private PreferenceObserver _preferences;
        private MemoryTrimObserver _trim;
        private AndroidNetwork _network;
        private TextField _editing;
        private IxenAccessibilityProvider _accessibility;
        private readonly Handler _main = new Handler(Looper.MainLooper);

        private void Init()
        {
            Focusable = true;
            FocusableInTouchMode = true;

            _skCanvasView = new SKCanvasView(Context);

            _host = new IxenHost(new IxenSurface(), RequestFrame,
                new AndroidScheduler(), new AndroidClipboard(Context), SetCursor,
                new AssetImageSource(Context?.Assets), WakeFrame,
                () => IsShown);

            _host.Surface.Files = new AndroidFilePicker(Context);
            _network = new AndroidNetwork(Context);
            _host.Surface.Network = _network;
            _host.Surface.SpatialNavigation = IsTelevision(Context);

            IxenSynchronizationContext.Install(_host.Surface);

            _skCanvasView.PaintSurface += OnPaintSurface;
            _skCanvasView.Touch += OnTouch;
            _skCanvasView.Hover += OnHover;

            AddView(_skCanvasView);
        }

        public bool SpatialNavigation
        {
            get => _host.Surface.SpatialNavigation;
            set => _host.Surface.SpatialNavigation = value;
        }

        private static bool IsTelevision(Context context)
        {
            var modes = context?.GetSystemService(Context.UiModeService) as global::Android.App.UiModeManager;

            return modes != null && modes.CurrentModeType == global::Android.Content.Res.UiMode.TypeTelevision;
        }

        private GpuPresenter _gpu;

        public bool PreferGpu
        {
            get => _gpu != null;
            set
            {
                if (value == (_gpu != null))
                {
                    return;
                }

                if (value)
                {
                    RemoveView(_skCanvasView);

                    _gpu = new GpuPresenter(Context, Produce) { Presented = OnPresented };
                    _gpu.View.Touch += OnTouch;
                    _gpu.View.Hover += OnHover;
                    _host.Surface.PreservesFrame = false;

                    if (_videos.Count > 0)
                    {
                        _gpu.BecomeOverlay();
                    }

                    AddView(_gpu.View);
                    _gpu.Schedule();

                    return;
                }

                GpuPresenter gpu = _gpu;

                _gpu = null;
                gpu.View.Touch -= OnTouch;
                gpu.View.Hover -= OnHover;
                gpu.Release();
                RemoveView(gpu.View);

                _host.Surface.PreservesFrame = true;

                AddView(_skCanvasView);
                _skCanvasView.Invalidate();
            }
        }

        private readonly System.Collections.Generic.List<VideoLayer> _videos =
            new System.Collections.Generic.List<VideoLayer>();

        public void AttachVideo(VideoViewport viewport, global::Android.Views.View video)
        {
            if (viewport == null)
            {
                throw new System.ArgumentNullException(nameof(viewport));
            }

            if (video == null)
            {
                throw new System.ArgumentNullException(nameof(video));
            }

            DetachVideo(video);

            var layer = new VideoLayer(viewport, video, _main);

            _videos.Add(layer);
            video.Visibility = ViewStates.Invisible;
            AddView(video, 0, new FrameLayout.LayoutParams(0, 0, GravityFlags.Left | GravityFlags.Top));

            if (_gpu != null && !_gpu.IsOverlay)
            {
                RemoveView(_gpu.View);
                _gpu.BecomeOverlay();
                AddView(_gpu.View);
                _gpu.Schedule();
            }

            layer.Place();
            RequestFrame();
        }

        public void DetachVideo(global::Android.Views.View video)
        {
            for (int index = _videos.Count - 1; index >= 0; index--)
            {
                if (_videos[index].Video == video)
                {
                    _videos[index].Release();
                    _videos.RemoveAt(index);
                    RemoveView(video);
                }
            }
        }

        private void RequestFrame()
        {
            if (_gpu != null && AndroidScheduler.InFrame)
            {
                _gpu.ProduceNow();
                return;
            }

            if (_gpu != null)
            {
                _gpu.Schedule();
                return;
            }

            _skCanvasView.Invalidate();
        }

        internal void AccessibilityActed() => RequestFrame();

        private void WakeFrame()
        {
            _main.Post(RunPostedWhileHidden);

            if (_gpu != null)
            {
                Post(RequestFrame);
                return;
            }

            _skCanvasView.PostInvalidate();
        }

        private void RunPostedWhileHidden()
        {
            if (!IsShown)
            {
                _host.RunPosted();
            }
        }

        protected override void OnWindowVisibilityChanged(ViewStates visibility)
        {
            base.OnWindowVisibilityChanged(visibility);

            if (_gpu == null)
            {
                return;
            }

            if (visibility == ViewStates.Visible)
            {
                _gpu.Resume();
                _gpu.Schedule();
            }
            else
            {
                _gpu.Pause();
            }
        }

        private bool PrefersReducedMotion()
        {
            ContentResolver resolver = Context?.ContentResolver;

            if (resolver == null)
            {
                return false;
            }

            try
            {
                return global::Android.Provider.Settings.Global.GetFloat(resolver,
                    global::Android.Provider.Settings.Global.AnimatorDurationScale, 1f) == 0f;
            }
            catch (Java.Lang.Exception)
            {
                return false;
            }
        }

        private const string HIGH_TEXT_CONTRAST = "high_text_contrast_enabled";

        private bool PrefersHighContrast()
        {
            ContentResolver resolver = Context?.ContentResolver;

            if (resolver == null)
            {
                return false;
            }

            try
            {
                return global::Android.Provider.Settings.Secure.GetInt(resolver, HIGH_TEXT_CONTRAST, 0) != 0;
            }
            catch (Java.Lang.Exception)
            {
                return false;
            }
        }

        private void Produce(SKCanvas canvas, int width, int height)
        {
            _host.Surface.Presentable = IsShown;

            float density = Context?.Resources?.DisplayMetrics?.Density ?? 1f;
            float fontScale = Context?.Resources?.Configuration?.FontScale ?? 1f;

            _host.Surface.Scale = density > 0 ? density : 1f;
            _host.Surface.FontScale = fontScale > 0 ? fontScale : 1f;
            _host.Paint(canvas, width, height);
            HideSoftKeyboardWithoutField();
            RevealFieldIfShrunk(height);
            _accessibility?.Sync();

            if (_gpu != null && _captured != null)
            {
                _gpu.Schedule();
            }
        }

        private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            Produce(e.Surface.Canvas, e.Info.Width, e.Info.Height);

            _paints++;

            if (_captured != null && _paints >= _capturePaints)
            {
                Capture(ReadFrame(e.Surface, e.Info.Width, e.Info.Height), e.Info.Width, e.Info.Height);
            }
            else if (_captured != null)
            {
                _skCanvasView.PostInvalidate();
            }
        }

        private bool _readingGpuFrame;

        private void OnPresented(SKSurface surface, int width, int height)
        {
            if (_captured == null || _readingGpuFrame)
            {
                return;
            }

            if (++_paints < _capturePaints)
            {
                return;
            }

            _readingGpuFrame = true;

            SKBitmap frame = ReadFrame(surface, width, height);

            Post(() =>
            {
                _readingGpuFrame = false;

                if (_captured == null)
                {
                    frame?.Dispose();
                    return;
                }

                Capture(frame, width, height);
            });
        }

        private void OnTouch(object sender, TouchEventArgs e)
        {
            MotionEvent motion = e.Event;

            if (motion == null)
            {
                return;
            }

            int index = motion.ActionIndex;
            PointerKind kind = KindOf(motion, index);

            switch (motion.ActionMasked)
            {
                case MotionEventActions.Down:
                case MotionEventActions.PointerDown:
                    PointerButton pressed = kind == PointerKind.Mouse ? ButtonOf(motion.ButtonState) : PointerButton.Left;

                    if (kind == PointerKind.Mouse)
                    {
                        _mouseButton = pressed;
                    }

                    _host.PointerDown(motion.GetX(index), motion.GetY(index), pressed,
                        kind, motion.GetPointerId(index), AndroidKeys.ToModifiers(motion.MetaState));
                    break;

                case MotionEventActions.Move:
                    for (int moved = 0; moved < motion.PointerCount; moved++)
                    {
                        _host.PointerMove(motion.GetX(moved), motion.GetY(moved), KindOf(motion, moved),
                            motion.GetPointerId(moved));
                    }
                    break;

                case MotionEventActions.PointerUp:
                    _host.PointerUp(motion.GetX(index), motion.GetY(index), Released(kind),
                        kind, motion.GetPointerId(index), AndroidKeys.ToModifiers(motion.MetaState));
                    break;

                case MotionEventActions.Up:
                    _host.PointerUp(motion.GetX(index), motion.GetY(index), Released(kind),
                        kind, motion.GetPointerId(index), AndroidKeys.ToModifiers(motion.MetaState));

                    if (kind != PointerKind.Mouse)
                    {
                        _host.PointerLeave();
                    }

                    SyncSoftKeyboard();
                    break;

                case MotionEventActions.Cancel:
                    _host.PointerCaptureLost();
                    break;

                default:
                    return;
            }

            e.Handled = true;
        }

        private PointerButton _mouseButton = PointerButton.Left;
        private AndroidCursors _cursors;

        private static PointerKind KindOf(MotionEvent motion, int index)
            => motion.GetToolType(index) == MotionEventToolType.Mouse ? PointerKind.Mouse : PointerKind.Touch;

        private static PointerButton ButtonOf(MotionEventButtonState state)
        {
            if ((state & MotionEventButtonState.Secondary) != 0)
            {
                return PointerButton.Right;
            }

            if ((state & MotionEventButtonState.Tertiary) != 0)
            {
                return PointerButton.Middle;
            }

            return PointerButton.Left;
        }

        private PointerButton Released(PointerKind kind)
            => kind == PointerKind.Mouse ? _mouseButton : PointerButton.Left;

        private void OnHover(object sender, HoverEventArgs e)
        {
            MotionEvent motion = e.Event;

            if (motion == null || motion.GetToolType(0) != MotionEventToolType.Mouse)
            {
                e.Handled = false;
                return;
            }

            switch (motion.ActionMasked)
            {
                case MotionEventActions.HoverEnter:
                case MotionEventActions.HoverMove:
                    _host.PointerMove(motion.GetX(), motion.GetY());
                    break;

                case MotionEventActions.HoverExit:
                    _host.PointerLeave();
                    break;

                default:
                    e.Handled = false;
                    return;
            }

            e.Handled = true;
        }

        private void SetCursor(CursorKind kind, CursorImage image)
        {
            if (!System.OperatingSystem.IsAndroidVersionAtLeast(24))
            {
                return;
            }

            _cursors ??= new AndroidCursors();
            PointerIcon = _cursors.Get(Context, kind, image);
        }

        public override bool OnGenericMotionEvent(MotionEvent e)
        {
            if (e == null || e.Action != MotionEventActions.Scroll)
            {
                return base.OnGenericMotionEvent(e);
            }

            float deltaX = e.GetAxisValue(Axis.Hscroll);
            float deltaY = e.GetAxisValue(Axis.Vscroll);

            if (deltaX == 0 && deltaY == 0)
            {
                return base.OnGenericMotionEvent(e);
            }

            _host.PointerWheel(e.GetX() - PaddingLeft, e.GetY() - PaddingTop, deltaX, deltaY,
                AndroidKeys.ToModifiers(e.MetaState));

            return true;
        }

        public override AccessibilityNodeProvider AccessibilityNodeProvider
            => _accessibility ??= new IxenAccessibilityProvider(this, _host.Surface);

        public override bool OnCheckIsTextEditor() => _host.FocusedElement is TextField;

        public override IInputConnection OnCreateInputConnection(EditorInfo outAttrs)
        {
            if (!(_host.FocusedElement is TextField))
            {
                return null;
            }

            if (outAttrs != null)
            {
                outAttrs.InputType = InputTypeFor(_host.FocusedElement as TextField);
                outAttrs.ImeOptions = ImeFlags.NoExtractUi;

                if (_host.FocusedElement is TextField field)
                {
                    if (!field.Multiline)
                    {
                        outAttrs.ImeOptions |= (ImeFlags)ImeAction.Done;
                    }

                    outAttrs.InitialSelStart = field.SelectionStart;
                    outAttrs.InitialSelEnd = field.SelectionStart + field.SelectionLength;
                }
            }

            return new IxenInputConnection(this, _host);
        }

        private static InputTypes InputTypeFor(TextField field)
        {
            if (field == null)
            {
                return InputTypes.ClassText;
            }

            if (field.Password)
            {
                return InputTypes.ClassText
                    | InputTypes.TextVariationPassword
                    | InputTypes.TextFlagNoSuggestions;
            }

            return field.Multiline
                ? InputTypes.ClassText | InputTypes.TextFlagMultiLine
                : InputTypes.ClassText;
        }

        public bool Offer(Key key)
        {
            return _host.KeyDown(key, KeyModifiers.None);
        }

        internal bool OfferBack(KeyModifiers modifiers = KeyModifiers.None, bool repeat = false)
        {
            bool dismissed = _host.KeyDown(Key.Escape, modifiers, repeat);
            _host.KeyUp(Key.Escape, modifiers);

            return dismissed || _host.KeyDown(Key.Back, modifiers, repeat);
        }

        internal bool TakeKeyedBack(out bool handled)
        {
            handled = _backHandled;
            bool pending = _backPending;
            _backPending = false;
            return pending;
        }

        protected override void OnAttachedToWindow()
        {
            base.OnAttachedToWindow();

            _backGesture = BackGesture.Register(this);
            _preferences = PreferenceObserver.Register(Context, OnPreferences,
                global::Android.Provider.Settings.Global.GetUriFor(
                    global::Android.Provider.Settings.Global.AnimatorDurationScale),
                global::Android.Provider.Settings.Secure.GetUriFor(HIGH_TEXT_CONTRAST));
            _trim = MemoryTrimObserver.Register(Context, _host.ReleaseCaches);
            _network.Attach();

            if (RootView?.FindFocus() == null)
            {
                RequestFocus();
            }

            OnPreferences();
        }

        private void OnPreferences()
        {
            if (_captured != null)
            {
                return;
            }

            _host.Surface.ReducedMotion = PrefersReducedMotion();
            _host.Surface.HighContrast = PrefersHighContrast();
            RequestFrame();
        }

        protected override void OnDetachedFromWindow()
        {
            _preferences?.Release();
            _preferences = null;
            _trim?.Release();
            _trim = null;
            _backGesture?.Release();
            _backGesture = null;
            _network.Detach();

            base.OnDetachedFromWindow();
        }

        public override WindowInsets OnApplyWindowInsets(WindowInsets insets)
        {
            if (insets == null || !System.OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                return base.OnApplyWindowInsets(insets);
            }

            global::Android.Graphics.Insets safe = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            global::Android.Graphics.Insets ime = insets.GetInsets(WindowInsets.Type.Ime());

            SetPadding(safe.Left, safe.Top, safe.Right, System.Math.Max(safe.Bottom, ime.Bottom));

            return WindowInsets.Consumed;
        }

        private int _canvasHeight;

        private void RevealFieldIfShrunk(int height)
        {
            bool shrunk = _canvasHeight > 0 && height < _canvasHeight;

            _canvasHeight = height;

            if (!shrunk || !(_host.FocusedElement is TextField field))
            {
                return;
            }

            if (ScrollNavigator.IntoView(field))
            {
                WakeFrame();
            }
        }

        public override bool DispatchKeyEvent(KeyEvent e)
        {
            if (e == null || AndroidKeys.IsSystemKey(e.KeyCode))
            {
                return base.DispatchKeyEvent(e);
            }

            bool isBack = e.KeyCode == Keycode.Back;
            bool isMedia = AndroidKeys.IsMediaKey(e.KeyCode);
            KeyModifiers modifiers = AndroidKeys.ToModifiers(e.MetaState);

            if (e.Action == KeyEventActions.Down && OpensKeyboard(e))
            {
                _softKeyboardShown = false;
                SyncSoftKeyboard();
                return true;
            }

            switch (e.Action)
            {
                case KeyEventActions.Down:
                    bool handled = isBack
                        ? OfferBack(modifiers, e.RepeatCount > 0)
                        : _host.KeyDown(AndroidKeys.ToKey(e.KeyCode), modifiers, e.RepeatCount > 0);

                    if (isBack)
                    {
                        _backHandled = handled;
                        _backPending = true;

                        return handled || base.DispatchKeyEvent(e);
                    }

                    if (isMedia)
                    {
                        _mediaHandled = handled;

                        return handled || base.DispatchKeyEvent(e);
                    }

                    int unicode = e.UnicodeChar;

                    if (unicode != 0)
                    {
                        _host.TextInput(((char)unicode).ToString());
                    }

                    return true;

                case KeyEventActions.Up:
                    _host.KeyUp(AndroidKeys.ToKey(e.KeyCode), modifiers);

                    if (isBack)
                    {
                        if (!TakeKeyedBack(out bool backHandled) || backHandled)
                        {
                            return true;
                        }

                        if (BackUnclaimed != null)
                        {
                            BackUnclaimed();
                            return true;
                        }

                        return base.DispatchKeyEvent(e);
                    }

                    if (isMedia && !_mediaHandled)
                    {
                        return base.DispatchKeyEvent(e);
                    }

                    return true;
            }

            return base.DispatchKeyEvent(e);
        }

        internal void SyncSoftKeyboard()
        {
            var field = _host.FocusedElement as TextField;
            bool wanted = field != null;
            bool moved = field != _editing;

            if (wanted == _softKeyboardShown && !moved)
            {
                return;
            }

            _softKeyboardShown = wanted;
            _editing = field;

            if (!(Context?.GetSystemService(Context.InputMethodService) is InputMethodManager manager))
            {
                return;
            }

            if (moved && wanted)
            {
                manager.RestartInput(this);
            }

            if (wanted)
            {
                RequestFocus();
                manager.ShowSoftInput(this, ShowFlags.Implicit);
                return;
            }

            manager.HideSoftInputFromWindow(WindowToken, HideSoftInputFlags.None);
        }

        private bool _hadField;

        private void HideSoftKeyboardWithoutField()
        {
            bool hasField = _host.FocusedElement is TextField;
            bool left = _hadField && !hasField;

            _hadField = hasField;

            if (!hasField && (_softKeyboardShown || left))
            {
                _editing = null;
                _softKeyboardShown = true;
                DismissSoftKeyboard();

                if (left && Context?.GetSystemService(Context.InputMethodService) is InputMethodManager manager)
                {
                    manager.RestartInput(this);
                }
            }
        }

        private bool OpensKeyboard(KeyEvent e)
        {
            return e.KeyCode == Keycode.DpadCenter && _host.FocusedElement is TextField field && field.IsEnabled;
        }

        internal void DismissSoftKeyboard()
        {
            if (!_softKeyboardShown)
            {
                return;
            }

            _softKeyboardShown = false;

            if (Context?.GetSystemService(Context.InputMethodService) is InputMethodManager manager)
            {
                manager.HideSoftInputFromWindow(WindowToken, HideSoftInputFlags.None);
            }
        }

        private int _capturePaints;
        private int _paints;
        private System.Action<IxenFrameCapture> _captured;

        public void CaptureAfter(int paints, System.Action<IxenFrameCapture> captured)
        {
            _capturePaints = paints < 1 ? 1 : paints;
            _captured = captured;

            _host.Surface.ReducedMotion = true;
        }

        private void Capture(SKBitmap frame, int width, int height)
        {
            System.Action<IxenFrameCapture> captured = _captured;

            _captured = null;

            using SKBitmap host = frame;
            using SKBitmap library = _host.Surface.RenderToBitmap();
            using var capture = new IxenFrameCapture(host, library, width, height,
                _host.Surface.Scale, _host.Surface.FontScale);

            captured(capture);
        }

        private static SKBitmap ReadFrame(SKSurface surface, int width, int height)
        {
            if (surface == null)
            {
                return null;
            }

            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));

            if (surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0))
            {
                return bitmap;
            }

            bitmap.Dispose();

            return null;
        }

        public IxenHost Host => _host;

        public VisualElement Root
        {
            get => _host.Root;
            set => _host.Root = value;
        }

        public System.Action BackUnclaimed { get; set; }

        public Component RootComponent
        {
            set => _host.Root = value?.Initialize();
        }

        public IImageSource ImageSource
        {
            get => _host.Surface.ImageSource;
            set => _host.Surface.ImageSource = value;
        }
    }
}
