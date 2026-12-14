namespace Ixen.Core.Language.Xnl
{
    internal sealed class XnlLocation
    {
        internal static readonly XnlLocation None = new XnlLocation(XnlLocationKind.None, null, null, 0, 0, null);

        internal XnlLocationKind Kind { get; }
        internal string Name { get; }
        internal string TypeName { get; }
        internal int SpanStart { get; }
        internal int SpanLength { get; }
        internal XnlCompletionContext Binding { get; }

        internal XnlLocation(XnlLocationKind kind, string name, string typeName, int spanStart, int spanLength,
            XnlCompletionContext binding)
        {
            Kind = kind;
            Name = name;
            TypeName = typeName;
            SpanStart = spanStart;
            SpanLength = spanLength;
            Binding = binding;
        }
    }
}
