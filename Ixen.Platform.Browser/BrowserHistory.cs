using Ixen.Core.Components;
using System;

namespace Ixen.Platform.Browser
{
    internal static class BrowserHistory
    {
        private static Navigator _navigator;
        private static string _location;
        private static string _previous;
        private static string _next;
        private static int _position;
        private static int _top;
        private static bool _applying;

        internal static void Follow(Navigator navigator)
        {
            if (_navigator != null)
            {
                _navigator.Changed -= OnChanged;
            }

            _navigator = navigator;

            if (navigator == null)
            {
                return;
            }

            string start = BrowserInterop.HistoryStart();

            if (!string.IsNullOrEmpty(start))
            {
                navigator.Replace(start);
            }

            _position = 0;
            _top = 0;
            Remember();
            BrowserInterop.HistoryWrite(UrlOf(navigator.Location), _position, false);

            navigator.Changed += OnChanged;
        }

        private static string UrlOf(string location) => "#" + location;

        private static void Remember()
        {
            _location = _navigator.Location;
            _previous = _navigator.Previous;
            _next = _navigator.Next;
        }

        private static void OnChanged(object sender, EventArgs e)
        {
            Navigator navigator = _navigator;
            string was = _location;
            string wasPrevious = _previous;
            string wasNext = _next;

            Remember();

            if (_applying || navigator.Location == was && navigator.Previous == wasPrevious)
            {
                return;
            }

            if (navigator.Location == wasPrevious && navigator.Next == was && _position > 0)
            {
                _position--;
                BrowserInterop.HistoryGo(-1);
            }
            else if (navigator.Previous == was && navigator.Location == wasNext && _position < _top)
            {
                _position++;
                BrowserInterop.HistoryGo(1);
            }
            else if (navigator.Previous == was)
            {
                _position++;
                _top = _position;
                BrowserInterop.HistoryWrite(UrlOf(navigator.Location), _position, true);
            }
            else
            {
                BrowserInterop.HistoryWrite(UrlOf(navigator.Location), _position, false);
            }
        }

        internal static void Popped(int position, string location)
        {
            Navigator navigator = _navigator;

            if (navigator == null)
            {
                return;
            }

            _applying = true;

            try
            {
                if (position < 0)
                {
                    navigator.Navigate(location);
                    _position++;
                    _top = _position;
                    BrowserInterop.HistoryWrite(UrlOf(navigator.Location), _position, false);
                    return;
                }

                while (position < _position && navigator.CanGoBack)
                {
                    navigator.Back();
                    _position--;
                }

                while (position > _position && navigator.CanGoForward)
                {
                    navigator.Forward();
                    _position++;
                }

                _position = position;

                if (!string.IsNullOrEmpty(location) && navigator.Location != Navigator.Normalized(location))
                {
                    navigator.Replace(location);
                }
            }
            finally
            {
                _applying = false;
                Remember();
            }
        }
    }
}
