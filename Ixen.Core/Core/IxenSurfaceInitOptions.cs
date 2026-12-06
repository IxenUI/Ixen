namespace Ixen.Core
{
    public class IxenSurfaceInitOptions
    {
        public string Title { get; set; } = "Ixen";
        public int Width { get; set; } = 640;
        public int Height { get; set; } = 480;
        public bool Maximized { get; set; } = false;
        public WindowPlacement Placement { get; set; }
        public bool PreferGpu { get; set; } = false;
        public string Icon { get; set; }
        public bool ExtendIntoTitleBar { get; set; } = false;
        public bool Topmost { get; set; } = false;
        public bool Borderless { get; set; } = false;
        public bool Resizable { get; set; } = true;
        public bool ShowInTaskbar { get; set; } = true;
        public bool CenterOnScreen { get; set; } = false;
    }
}
