using Ixen.Core;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserScheduler : IFrameScheduler
    {
        private readonly List<Action<long>> _frames = new();
        private readonly List<Action<long>> _delivering = new();

        internal Action Entered;

        internal bool WantsFrames => _frames.Count > 0;

        public IDisposable Schedule(int delayMilliseconds, bool repeat, Action callback)
        {
            var entry = new Entry(this, callback, repeat);
            int delay = Math.Max(0, delayMilliseconds);

            entry.Timer = new Timer(_ => entry.Fire(), null, delay, repeat ? Math.Max(1, delay) : Timeout.Infinite);

            return entry;
        }

        public IDisposable ScheduleFrames(Action<long> onFrame)
        {
            _frames.Add(onFrame);
            BrowserInterop.RequestFrame();

            return new Subscription(this, onFrame);
        }

        internal void Deliver(double timeMilliseconds)
        {
            if (_frames.Count == 0)
            {
                return;
            }

            long nanos = (long)(timeMilliseconds * 1_000_000);

            _delivering.Clear();
            _delivering.AddRange(_frames);

            foreach (Action<long> frame in _delivering)
            {
                if (_frames.Contains(frame))
                {
                    frame(nanos);
                }
            }

            _delivering.Clear();
        }

        private sealed class Subscription : IDisposable
        {
            private readonly BrowserScheduler _owner;
            private readonly Action<long> _frame;

            internal Subscription(BrowserScheduler owner, Action<long> frame)
            {
                _owner = owner;
                _frame = frame;
            }

            public void Dispose() => _owner._frames.Remove(_frame);
        }

        private sealed class Entry : IDisposable
        {
            private readonly BrowserScheduler _owner;
            private readonly Action _callback;
            private readonly bool _repeat;
            private bool _cancelled;

            internal Timer Timer;

            internal Entry(BrowserScheduler owner, Action callback, bool repeat)
            {
                _owner = owner;
                _callback = callback;
                _repeat = repeat;
            }

            internal void Fire()
            {
                if (_cancelled)
                {
                    return;
                }

                if (!_repeat)
                {
                    Dispose();
                }

                _owner.Entered?.Invoke();
                _callback();
            }

            public void Dispose()
            {
                _cancelled = true;
                Timer?.Dispose();
            }
        }
    }
}
