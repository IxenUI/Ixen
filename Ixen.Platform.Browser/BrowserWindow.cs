using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Platform.Browser.Accessibility;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserWindow
    {
        internal static BrowserWindow Current;

        private readonly IxenSurface _ixenSurface;
        private readonly IxenHost _host;
        private readonly BrowserScheduler _scheduler = new();
        private readonly PixelBuffer _pixelBuffer = new();

        private readonly BrowserClipboard _clipboard = new();
        private readonly BrowserNetwork _network = new();
        private readonly IxenSynchronizationContext _context;

        private SKSurface _surface;
        private bool _textActive;
        private float _textX;
        private float _textY;
        private float _textHeight;
        private bool _textMasked;
        private bool _textMultiline;
        private string _textLabel;
        private string _textValue;
        private int _textStart;
        private int _textEnd;
        private bool _textBackward;
        private const long ACCESSIBILITY_PERIOD_MS = 100;

        private readonly BrowserAccessibility _accessibility;
        private bool _accessibilityUrgent = true;
        private int _wholePresents;
        private int _partialPresents;
        private long _partialPixels;
        private long _accessibilityAt;
        private IDisposable _accessibilityLater;
        private IntPtr _pixels;
        private int _width;
        private int _height;

        internal BrowserWindow(IxenSurface ixenSurface, Uri baseAddress)
        {
            _ixenSurface = ixenSurface;
            _ixenSurface.PreservesFrame = true;

            _host = new IxenHost(ixenSurface, BrowserInterop.RequestFrame, _scheduler, _clipboard, SetCursor,
                new BrowserImageSource(baseAddress));

            _context = IxenSynchronizationContext.Install(ixenSurface);
            _scheduler.Entered = Enter;

            _accessibility = new BrowserAccessibility(ixenSurface);

            if (_ixenSurface.Files == null)
            {
                _ixenSurface.Files = new BrowserFilePicker();
            }

            _ixenSurface.Network = _network;
            BrowserPreferences.Apply(_ixenSurface);

            _ixenSurface.TitleChanged += OnTitleChanged;
            OnTitleChanged();
        }

        internal IxenHost Host => _host;

        internal void Enter()
        {
            if (SynchronizationContext.Current != _context)
            {
                SynchronizationContext.SetSynchronizationContext(_context);
            }
        }

        private void OnTitleChanged()
        {
            if (!string.IsNullOrEmpty(_ixenSurface.Title))
            {
                BrowserInterop.SetTitle(_ixenSurface.Title);
            }
        }

        private const int POINTER_MOVE = 0;
        private const int POINTER_DOWN = 1;
        private const int POINTER_UP = 2;
        private const int POINTER_LEAVE = 3;
        private const int POINTER_CANCEL = 4;
        private const int KIND_TOUCH = 1;

        private string _cursor;

        private void SetCursor(CursorKind kind, CursorImage image)
        {
            string css = BrowserCursors.Css(kind, image);

            if (css != _cursor)
            {
                _cursor = css;
                BrowserInterop.SetCursor(css);
            }
        }

        private static PointerButton ButtonOf(int button)
        {
            switch (button)
            {
                case 0:
                    return PointerButton.Left;
                case 1:
                    return PointerButton.Middle;
                case 2:
                    return PointerButton.Right;
                default:
                    return PointerButton.None;
            }
        }

        internal void Pointer(int action, float x, float y, int button, int kind, int pointerId, int modifiers)
        {
            PointerKind pointerKind = kind == KIND_TOUCH ? PointerKind.Touch : PointerKind.Mouse;
            KeyModifiers keys = BrowserKeys.Modifiers(modifiers);

            if (action != POINTER_MOVE)
            {
                _accessibilityUrgent = true;
            }

            switch (action)
            {
                case POINTER_MOVE:
                    _host.PointerMove(x, y, pointerKind, pointerId);
                    break;
                case POINTER_DOWN:
                    _host.PointerDown(x, y, ButtonOf(button), pointerKind, pointerId, keys);
                    break;
                case POINTER_UP:
                    _host.PointerUp(x, y, ButtonOf(button), pointerKind, pointerId, keys);
                    break;
                case POINTER_LEAVE:
                    _host.PointerLeave();
                    break;
                case POINTER_CANCEL:
                    _host.PointerCaptureLost();
                    break;
            }
        }

        internal void Wheel(float x, float y, float deltaX, float deltaY, int modifiers)
            => _host.PointerWheel(x, y, deltaX, deltaY, BrowserKeys.Modifiers(modifiers));

        internal bool KeyDown(string code, string key, int modifiers, bool repeat)
        {
            Key mapped = BrowserKeys.Map(code, key);

            _accessibilityUrgent = true;

            return mapped != Key.None && _host.KeyDown(mapped, BrowserKeys.Modifiers(modifiers), repeat);
        }

        internal void KeyUp(string code, string key, int modifiers)
        {
            Key mapped = BrowserKeys.Map(code, key);

            if (mapped != Key.None)
            {
                _host.KeyUp(mapped, BrowserKeys.Modifiers(modifiers));
            }
        }

        internal void Text(string text)
        {
            _accessibilityUrgent = true;
            _host.TextInput(text);
        }

        internal void Composition(string text, int caret)
        {
            _accessibilityUrgent = true;

            if (string.IsNullOrEmpty(text))
            {
                _host.CancelComposition();
                return;
            }

            _host.Composition(text, Math.Max(0, Math.Min(caret, text.Length)));
        }

        internal void Commit(string text)
        {
            _accessibilityUrgent = true;

            if (string.IsNullOrEmpty(text))
            {
                _host.CancelComposition();
                return;
            }

            _host.CommitComposition(text);
        }

        internal void Paste(string text, string code, string key, int modifiers)
        {
            _clipboard.Pasted(text);
            KeyDown(code, key, modifiers, false);
        }

        internal bool AcceptsFiles => _ixenSurface.AcceptsDrops;

        internal void DropFiles(float x, float y, string files)
        {
            IReadOnlyList<string> dropped = BrowserFilePicker.Adopt(_ixenSurface.Files as BrowserFilePicker, files);

            if (dropped.Count == 0)
            {
                return;
            }

            _accessibilityUrgent = true;

            var paths = new string[dropped.Count];

            for (int index = 0; index < paths.Length; index++)
            {
                paths[index] = dropped[index];
            }

            _host.PointerDrop(x, y, paths);
        }

        internal bool IsTextActive => _ixenSurface.FocusedElement is TextField focused && focused.IsEnabled;

        private void SyncTextInput()
        {
            TextField field = IsTextActive ? (TextField)_ixenSurface.FocusedElement : null;
            float x = 0;
            float y = 0;
            float height = 0;
            bool masked = false;
            bool multiline = false;
            string label = null;
            string value = null;
            int start = 0;
            int end = 0;
            bool backward = false;

            if (field != null)
            {
                field.CaretBounds(field.IsComposing ? field.CompositionStart : field.DisplayCaret, out x, out y, out height);
                masked = field.Password;
                multiline = field.Multiline;
                label = _accessibility.FocusedName ?? field.Placeholder;
                value = field.IsComposing ? _textValue : field.DisplayText;
                start = field.SelectionStart;
                end = start + field.SelectionLength;
                backward = field.CaretIndex == start && end > start;
            }

            bool active = field != null;

            if (active == _textActive && x == _textX && y == _textY && height == _textHeight
                && masked == _textMasked && multiline == _textMultiline && label == _textLabel
                && value == _textValue && start == _textStart && end == _textEnd && backward == _textBackward)
            {
                return;
            }

            _textActive = active;
            _textX = x;
            _textY = y;
            _textHeight = height;
            _textMasked = masked;
            _textMultiline = multiline;
            _textLabel = label;
            _textValue = value;
            _textStart = start;
            _textEnd = end;
            _textBackward = backward;

            BrowserInterop.SetTextInput(active, x, y, height, masked, multiline, label, value ?? string.Empty,
                start, end, backward);
        }

        internal void PreferencesChanged()
        {
            BrowserPreferences.Apply(_ixenSurface);
            BrowserInterop.RequestFrame();
        }

        internal void NetworkChanged() => _network.Changed();

        internal void HistoryPopped(int position, string location)
        {
            _accessibilityUrgent = true;
            _ixenSurface.Post(() => BrowserHistory.Popped(position, location));
        }

        internal string Describe()
            => "online=" + (_ixenSurface.Connectivity.IsOnline ? "1" : "0")
                + ";reducedMotion=" + (_ixenSurface.ReducedMotion ? "1" : "0")
                + ";highContrast=" + (_ixenSurface.HighContrast ? "1" : "0")
                + ";palette=" + (_ixenSurface.SystemColors == null ? "-" : _ixenSurface.SystemColors.Surface)
                + ";whole=" + _wholePresents
                + ";partial=" + _partialPresents
                + ";partialPixels=" + _partialPixels;

        internal void RepaintWhole()
        {
            _ixenSurface.InvalidateVisual();
            BrowserInterop.RequestFrame();
        }

        internal void Accessible(int id, int kind)
        {
            _accessibilityUrgent = true;
            _accessibility.Act(id, kind);
        }

        private void SyncAccessibility()
        {
            long now = Stopwatch.GetTimestamp();
            long wait = ACCESSIBILITY_PERIOD_MS - (now - _accessibilityAt) * 1000 / Stopwatch.Frequency;

            if (!_accessibilityUrgent && wait > 0)
            {
                _accessibilityLater ??= _scheduler.Schedule((int)wait, false, OnAccessibilityDue);
                return;
            }

            _accessibilityLater?.Dispose();
            _accessibilityLater = null;
            _accessibilityUrgent = false;
            _accessibilityAt = now;
            _accessibility.Sync();
        }

        private void OnAccessibilityDue()
        {
            _accessibilityLater = null;
            BrowserInterop.RequestFrame();
        }

        internal unsafe void Frame(double time, int width, int height, double ratio)
        {
            _scheduler.Deliver(time);

            _ixenSurface.Scale = (float)ratio;
            _pixelBuffer.EnsureAlloc(width, height);

            SKSurface surface = Surface(width, height);

            if (surface != null)
            {
                _host.Paint(surface.Canvas, width, height);

                if (!PresentPainted(width, height))
                {
                    var pixels = new Span<byte>((void*)_pixelBuffer.Ptr, _pixelBuffer.RowBytes * height);

                    BrowserInterop.Present(pixels, width, height);
                    _wholePresents++;
                }

                SyncAccessibility();
                SyncTextInput();
            }

            if (_scheduler.WantsFrames || _ixenSurface.IsDirty)
            {
                BrowserInterop.RequestFrame();
            }
        }

        private unsafe bool PresentPainted(int width, int height)
        {
            int count = _ixenSurface.PaintedCount;

            if (count < 0)
            {
                return false;
            }

            int stride = _pixelBuffer.RowBytes;

            for (int index = 0; index < count; index++)
            {
                _ixenSurface.PaintedRect(index, out int left, out int top, out int right, out int bottom);

                left = Math.Max(0, left);
                top = Math.Max(0, top);
                right = Math.Min(width, right);
                bottom = Math.Min(height, bottom);

                if (right <= left || bottom <= top)
                {
                    continue;
                }

                var rows = new Span<byte>((byte*)_pixelBuffer.Ptr + (long)top * stride, (bottom - top) * stride);

                if (!BrowserInterop.PresentRows(rows, width, height, left, top, right, bottom))
                {
                    return false;
                }

                _partialPixels += (long)(right - left) * (bottom - top);
            }

            if (count > 0)
            {
                _partialPresents++;
            }

            return true;
        }

        private SKSurface Surface(int width, int height)
        {
            if (_surface != null && width == _width && height == _height && _pixelBuffer.Ptr == _pixels)
            {
                return _surface;
            }

            _surface?.Dispose();

            var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);

            _surface = SKSurface.Create(info, _pixelBuffer.Ptr, _pixelBuffer.RowBytes);
            _pixels = _pixelBuffer.Ptr;
            _width = width;
            _height = height;

            return _surface;
        }
    }
}
