using Ixen.Core.Input;
using System.Collections.Generic;

namespace Ixen.Platform.Browser
{
    internal static class BrowserKeys
    {
        private static readonly Dictionary<string, Key> _codes = new Dictionary<string, Key>
        {
            ["Escape"] = Key.Escape,
            ["Tab"] = Key.Tab,
            ["Enter"] = Key.Enter,
            ["NumpadEnter"] = Key.Enter,
            ["Space"] = Key.Space,
            ["Backspace"] = Key.Backspace,
            ["Delete"] = Key.Delete,
            ["Insert"] = Key.Insert,
            ["ArrowLeft"] = Key.Left,
            ["ArrowRight"] = Key.Right,
            ["ArrowUp"] = Key.Up,
            ["ArrowDown"] = Key.Down,
            ["Home"] = Key.Home,
            ["End"] = Key.End,
            ["PageUp"] = Key.PageUp,
            ["PageDown"] = Key.PageDown,
            ["ShiftLeft"] = Key.Shift,
            ["ShiftRight"] = Key.Shift,
            ["ControlLeft"] = Key.Control,
            ["ControlRight"] = Key.Control,
            ["AltLeft"] = Key.Alt,
            ["AltRight"] = Key.Alt,
            ["MetaLeft"] = Key.Meta,
            ["MetaRight"] = Key.Meta,
            ["OSLeft"] = Key.Meta,
            ["OSRight"] = Key.Meta,
            ["ContextMenu"] = Key.ContextMenu,
            ["BrowserBack"] = Key.Back,
            ["MediaPlayPause"] = Key.MediaPlayPause,
            ["MediaStop"] = Key.MediaStop,
            ["MediaTrackNext"] = Key.MediaNext,
            ["MediaTrackPrevious"] = Key.MediaPrevious
        };

        private static readonly Dictionary<string, Key> _names = new Dictionary<string, Key>
        {
            ["MediaPlay"] = Key.MediaPlay,
            ["MediaPause"] = Key.MediaPause,
            ["MediaPlayPause"] = Key.MediaPlayPause,
            ["MediaStop"] = Key.MediaStop,
            ["MediaTrackNext"] = Key.MediaNext,
            ["MediaTrackPrevious"] = Key.MediaPrevious,
            ["BrowserBack"] = Key.Back
        };

        internal static Key Map(string code, string key)
        {
            if (!string.IsNullOrEmpty(key) && key.Length == 1)
            {
                char c = char.ToUpperInvariant(key[0]);

                if (c >= 'A' && c <= 'Z')
                {
                    return Key.A + (c - 'A');
                }
            }

            if (!string.IsNullOrEmpty(code))
            {
                if (code.Length == 6 && code.StartsWith("Digit") && char.IsDigit(code[5]))
                {
                    return Key.Digit0 + (code[5] - '0');
                }

                if (code.Length == 7 && code.StartsWith("Numpad") && char.IsDigit(code[6]))
                {
                    return Key.Digit0 + (code[6] - '0');
                }

                if (code.Length == 4 && code.StartsWith("Key") && code[3] >= 'A' && code[3] <= 'Z')
                {
                    return Key.A + (code[3] - 'A');
                }

                if (code.Length >= 2 && code.Length <= 3 && code[0] == 'F'
                    && int.TryParse(code.Substring(1), out int function) && function >= 1 && function <= 12)
                {
                    return Key.F1 + (function - 1);
                }

                if (_codes.TryGetValue(code, out Key found))
                {
                    return found;
                }
            }

            if (!string.IsNullOrEmpty(key) && _names.TryGetValue(key, out Key named))
            {
                return named;
            }

            return Key.None;
        }

        internal static KeyModifiers Modifiers(int bits) => (KeyModifiers)(bits & 15);
    }
}
