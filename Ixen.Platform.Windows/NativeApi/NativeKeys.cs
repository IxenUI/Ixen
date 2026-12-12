using Ixen.Core.Input;

namespace Ixen.Platform.Windows.NativeApi
{
    internal enum NativeImeKind
    {
        Update = 0,
        Commit = 1,
        Cancel = 2
    }

    internal enum NativeWindowArea
    {
        Client = 0,
        Caption = 1,
        Maximize = 2
    }

    internal enum NativeKeyKind
    {
        Down = 0,
        Up = 1,
        Char = 2
    }

    internal static class NativeCursors
    {
        internal static int ToNative(Ixen.Core.Visual.Styles.Descriptors.CursorKind kind)
        {
            switch (kind)
            {
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Hand: return 1;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Text: return 2;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Wait: return 3;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Crosshair: return 4;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.ResizeHorizontal: return 5;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.ResizeVertical: return 6;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.ResizeDiagonalUp: return 7;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.ResizeDiagonalDown: return 8;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Move: return 9;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.NotAllowed: return 10;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Help: return 11;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Progress: return 12;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Hidden: return 13;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.Drop: return 14;
                case Ixen.Core.Visual.Styles.Descriptors.CursorKind.NoDrop: return 15;
                default: return 0;
            }
        }
    }

    internal static class NativeKeys
    {
        private const int MOD_SHIFT = 1;
        private const int MOD_CONTROL = 2;
        private const int MOD_ALT = 4;
        private const int MOD_META = 8;

        internal const int VK_MEDIA_PAUSE = 256;

        internal static KeyModifiers ToModifiers(int modifiers)
        {
            KeyModifiers result = KeyModifiers.None;

            if ((modifiers & MOD_SHIFT) != 0)
            {
                result |= KeyModifiers.Shift;
            }

            if ((modifiers & MOD_CONTROL) != 0)
            {
                result |= KeyModifiers.Control;
            }

            if ((modifiers & MOD_ALT) != 0)
            {
                result |= KeyModifiers.Alt;
            }

            if ((modifiers & MOD_META) != 0)
            {
                result |= KeyModifiers.Meta;
            }

            return result;
        }

        internal static Key ToKey(int virtualKey)
        {
            if (virtualKey >= 0x41 && virtualKey <= 0x5A)
            {
                return Key.A + (virtualKey - 0x41);
            }

            if (virtualKey >= 0x30 && virtualKey <= 0x39)
            {
                return Key.Digit0 + (virtualKey - 0x30);
            }

            if (virtualKey >= 0x70 && virtualKey <= 0x7B)
            {
                return Key.F1 + (virtualKey - 0x70);
            }

            switch (virtualKey)
            {
                case 0x1B: return Key.Escape;
                case 0x09: return Key.Tab;
                case 0x0D: return Key.Enter;
                case 0x20: return Key.Space;
                case 0x08: return Key.Backspace;
                case 0x2E: return Key.Delete;
                case 0x2D: return Key.Insert;

                case 0x25: return Key.Left;
                case 0x27: return Key.Right;
                case 0x26: return Key.Up;
                case 0x28: return Key.Down;
                case 0x24: return Key.Home;
                case 0x23: return Key.End;
                case 0x21: return Key.PageUp;
                case 0x22: return Key.PageDown;

                case 0x10: return Key.Shift;
                case 0x11: return Key.Control;
                case 0x12: return Key.Alt;
                case 0x5B: return Key.Meta;
                case 0x5C: return Key.Meta;
                case 0x5D: return Key.ContextMenu;

                case 0xB3: return Key.MediaPlayPause;
                case 0xFA: return Key.MediaPlay;
                case VK_MEDIA_PAUSE: return Key.MediaPause;
                case 0xB2: return Key.MediaStop;
                case 0xB0: return Key.MediaNext;
                case 0xB1: return Key.MediaPrevious;

                default: return Key.None;
            }
        }
    }
}
