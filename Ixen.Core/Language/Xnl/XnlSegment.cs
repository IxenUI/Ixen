namespace Ixen.Core.Language.Xnl
{
    internal sealed class XnlSegment
    {
        internal XnlSegment(string text, int origin, int lead)
        {
            Text = text;
            Origin = origin;
            Lead = lead;
        }

        internal string Text { get; }

        internal int Origin { get; }

        internal int Lead { get; }

        internal int SourceLength => Text.Length - Lead;
    }
}
