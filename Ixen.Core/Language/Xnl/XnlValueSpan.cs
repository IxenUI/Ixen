namespace Ixen.Core.Language.Xnl
{
    internal readonly struct XnlValueSpan
    {
        public XnlValueSpan(int index, int length, XnlValueSpanKind kind)
        {
            Index = index;
            Length = length;
            Kind = kind;
        }

        public int Index { get; }
        public int Length { get; }
        public XnlValueSpanKind Kind { get; }
    }
}
