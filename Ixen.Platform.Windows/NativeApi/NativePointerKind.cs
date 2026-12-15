namespace Ixen.Platform.Windows.NativeApi
{
    internal enum NativePointerKind
    {
        Move = 0,
        Down = 1,
        Up = 2,
        Leave = 3,
        CaptureLost = 4
    }

    internal enum NativeGlStatus
    {
        None = 0,
        Current = 1,
        Recreated = 2
    }

    internal enum NativeSystemChange
    {
        Preferences = 1,
        Dpi = 2,
        Taskbar = 3,
        Wake = 4
    }

    internal enum NativeProgressState
    {
        None = 0,
        Indeterminate = 1,
        Normal = 2,
        Error = 3,
        Paused = 4
    }

    internal enum NativeTrayKind
    {
        Select = 0,
        Menu = 1
    }

    internal enum NativeThumbFlag
    {
        Disabled = 1,
        Hidden = 2
    }

    internal enum NativeWindowStyle
    {
        Borderless = 1,
        FixedSize = 2,
        NoTaskbar = 4,
        Centered = 8
    }

    internal enum NativeCloseKind
    {
        Requested = 0,
        Forced = 1
    }

    internal enum NativeDragKind
    {
        Over = 0,
        Leave = 1
    }

    internal enum NativePickKind
    {
        File = 0,
        Files = 1,
        Folder = 2,
        Save = 3
    }

    internal enum NativePointerButton
    {
        None = 0,
        Left = 1,
        Middle = 2,
        Right = 3
    }
}
