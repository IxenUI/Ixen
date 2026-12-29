namespace Ixen.Core
{
    public interface IElementHost
    {
        IScheduler Scheduler { get; }
        IClipboard Clipboard { get; }
        IFilePicker Files { get; }
        IWindowControl Window { get; }
        string Title { get; set; }
        Connectivity Connectivity { get; }
        Visual.VisualElement PressedElement { get; }
        Visual.VisualElement FocusedElement { get; }

        void Focus(Visual.VisualElement element);
        void Focus(Visual.VisualElement element, bool reveal);

        void Post(System.Action action);

        void InvalidateVisual();
        void InvalidateVisual(Visual.VisualElement element);

        void StartAnimating(Visual.VisualElement element);
        void StopAnimating(Visual.VisualElement element);

        Input.KeyModifiers AcceleratorModifier { get; }

        bool Presentable { get; }
        bool SpatialNavigation { get; }
        bool ReducedMotion { get; }
        bool HighContrast { get; }
        float FontScale { get; }
        Visual.Classes.SystemPalette SystemColors { get; }

        event System.EventHandler PreferencesChanged;

        void SetToken(string name, string color);
        void ResetToken(string name);
        void ResetTokens();

        void ElementDetached(Visual.VisualElement element);
    }
}
