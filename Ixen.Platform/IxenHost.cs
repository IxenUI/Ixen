using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using SkiaSharp;
using System;
using System.Runtime.ExceptionServices;
using System.Text;

namespace Ixen.Platform
{
    public sealed class IxenHost
    {
        private readonly IxenSurface _surface;
        private readonly Action _requestRepaint;
        private readonly Func<bool> _canPresent;

        public IxenHost(IxenSurface surface, Action requestRepaint, IScheduler scheduler = null,
            IClipboard clipboard = null, Action<CursorKind, CursorImage> setCursor = null, IImageSource images = null,
            Action wake = null, Func<bool> canPresent = null)
        {
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
            _requestRepaint = requestRepaint;
            _canPresent = canPresent;

            _surface.Wake = wake ?? requestRepaint;
            _surface.PostedError = error => Fail(IxenErrorPhase.Posted, error);

            if (setCursor != null)
            {
                _surface.CursorSetter = setCursor;
            }

            if (scheduler is IFrameScheduler frames)
            {
                _surface.Scheduler = new HostFrameScheduler(this, frames);
            }
            else if (scheduler != null)
            {
                _surface.Scheduler = new HostScheduler(this, scheduler);
            }

            if (clipboard != null)
            {
                _surface.Clipboard = clipboard;
            }

            if (images != null && _surface.ImageSource == null)
            {
                _surface.ImageSource = images;
            }
        }

        public void RunPosted() => _surface.RunPosted();

        private class HostScheduler : IScheduler
        {
            protected readonly IxenHost Host;
            private readonly IScheduler _inner;

            internal HostScheduler(IxenHost host, IScheduler inner)
            {
                Host = host;
                _inner = inner;
            }

            public IDisposable Schedule(int delayMilliseconds, bool repeat, Action callback)
                => _inner.Schedule(delayMilliseconds, repeat, () => Guard(callback));

            protected void Guard(Action callback)
            {
                try
                {
                    callback();
                }
                catch (Exception error)
                {
                    Host.Fail(IxenErrorPhase.Timer, error);
                }
                finally
                {
                    Host.RepaintIfDirty();
                }
            }
        }

        private sealed class HostFrameScheduler : HostScheduler, IFrameScheduler
        {
            private readonly IFrameScheduler _frames;

            internal HostFrameScheduler(IxenHost host, IFrameScheduler frames)
                : base(host, frames)
            {
                _frames = frames;
            }

            public IDisposable ScheduleFrames(Action<long> onFrame)
                => _frames.ScheduleFrames(nanos =>
                {
                    try
                    {
                        onFrame(nanos);
                    }
                    catch (Exception error)
                    {
                        Host.Fail(IxenErrorPhase.Timer, error);
                    }
                    finally
                    {
                        Host.RepaintIfDirty();
                    }
                });
        }

        public event EventHandler<IxenErrorEventArgs> UnhandledError;

        private bool Report(IxenErrorPhase phase, Exception error)
        {
            EventHandler<IxenErrorEventArgs> handler = UnhandledError;

            if (handler == null)
            {
                return false;
            }

            var args = new IxenErrorEventArgs(phase, error);

            handler(this, args);

            return args.Handled;
        }

        private void Fail(IxenErrorPhase phase, Exception error)
        {
            if (!Report(phase, error))
            {
                ExceptionDispatchInfo.Capture(error).Throw();
            }
        }

        public IxenSurface Surface => _surface;

        public VisualElement Root
        {
            get => _surface.Root;
            set => _surface.Root = value;
        }

        public void Paint(SKCanvas canvas, int width, int height)
        {
            if (canvas == null || width <= 0 || height <= 0)
            {
                return;
            }

            try
            {
                _surface.ComputeLayout(width, height);
                _surface.Render(canvas);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Frame, error);
            }
        }

        public void PointerMove(float x, float y, PointerKind kind = PointerKind.Mouse,
            int pointerId = 0)
        {
            try
            {
                _surface.PointerMove(x, y, kind, pointerId);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerDown(float x, float y, PointerButton button,
            PointerKind kind = PointerKind.Mouse, int pointerId = 0, KeyModifiers modifiers = KeyModifiers.None)
        {
            try
            {
                _surface.PointerDown(x, y, button, kind, pointerId, modifiers);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerUp(float x, float y, PointerButton button,
            PointerKind kind = PointerKind.Mouse, int pointerId = 0, KeyModifiers modifiers = KeyModifiers.None)
        {
            try
            {
                _surface.PointerUp(x, y, button, kind, pointerId, modifiers);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerWheel(float x, float y, float deltaX, float deltaY,
            KeyModifiers modifiers = KeyModifiers.None)
        {
            try
            {
                _surface.PointerWheel(x, y, deltaX, deltaY, modifiers);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerWheelFling(float notchesPerSecondX, float notchesPerSecondY)
        {
            try
            {
                _surface.PointerWheelFling(notchesPerSecondX, notchesPerSecondY);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerDrop(float x, float y, object data)
        {
            try
            {
                _surface.PointerDrop(x, y, data);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public bool PointerDragOver(float x, float y, object data)
        {
            try
            {
                return _surface.PointerDragOver(x, y, data);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
                return false;
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerDragLeave()
        {
            try
            {
                _surface.PointerDragLeave();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void ReleaseCaches()
        {
            try
            {
                _surface.ReleaseCaches();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Frame, error);
            }
        }

        public void PointerLeave()
        {
            try
            {
                _surface.PointerLeaveSurface();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void PointerCaptureLost()
        {
            try
            {
                _surface.PointerCaptureLost();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Pointer, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public VisualElement FocusedElement => _surface.FocusedElement;

        public void Focus(VisualElement element)
        {
            try
            {
                _surface.Focus(element);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public bool KeyDown(Key key, KeyModifiers modifiers, bool? isRepeat = null)
        {
            try
            {
                return _surface.KeyDown(key, modifiers, isRepeat);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);

                return false;
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void KeyUp(Key key, KeyModifiers modifiers)
        {
            try
            {
                _surface.KeyUp(key, modifiers);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void Composition(string text, int caret)
        {
            try
            {
                _surface.Composition(text, caret);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void CommitComposition(string text)
        {
            try
            {
                _surface.CommitComposition(WithoutControlCharacters(text));
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void FinishComposition()
        {
            try
            {
                _surface.FinishComposition();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void CancelComposition()
        {
            try
            {
                _surface.CancelComposition();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public bool AllowsClose(Func<bool> ask)
        {
            if (ask == null)
            {
                return true;
            }

            try
            {
                return ask();
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Window, error);

                return true;
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        public void TextInput(string text)
        {
            string filtered = WithoutControlCharacters(text);

            if (string.IsNullOrEmpty(filtered))
            {
                return;
            }

            try
            {
                _surface.TextInput(filtered);
            }
            catch (Exception error)
            {
                Fail(IxenErrorPhase.Keyboard, error);
            }
            finally
            {
                RepaintIfDirty();
            }
        }

        private static string WithoutControlCharacters(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            int kept = 0;

            foreach (char c in text)
            {
                if (!char.IsControl(c))
                {
                    kept++;
                }
            }

            if (kept == text.Length)
            {
                return text;
            }

            if (kept == 0)
            {
                return null;
            }

            var builder = new StringBuilder(kept);

            foreach (char c in text)
            {
                if (!char.IsControl(c))
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private void RepaintIfDirty()
        {
            if (_canPresent != null)
            {
                _surface.Presentable = _canPresent();
            }

            if (_requestRepaint != null && _surface.IsDirty)
            {
                _requestRepaint();
            }
        }
    }
}
