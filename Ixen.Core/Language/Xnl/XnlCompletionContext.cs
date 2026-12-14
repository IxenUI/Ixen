using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal class XnlCompletionContext
    {
        private static readonly string[] NO_SCOPES = new string[0];

        internal static readonly XnlCompletionContext None
            = new XnlCompletionContext(XnlCompletionKind.None, null, null, 0, 0, new string[0]);

        internal XnlCompletionKind Kind { get; }
        internal string TypeName { get; }
        internal string PropertyName { get; }
        internal int SpanStart { get; }
        internal int SpanLength { get; }
        internal IReadOnlyList<string> Items { get; }
        internal string Expression { get; }
        internal bool TwoWay { get; }
        internal IReadOnlyList<string> Scopes { get; }

        internal XnlCompletionContext(XnlCompletionKind kind, string typeName, string propertyName,
            int spanStart, int spanLength, IReadOnlyList<string> items)
            : this(kind, typeName, propertyName, spanStart, spanLength, items, null, false, NO_SCOPES)
        {
        }

        internal XnlCompletionContext(XnlCompletionKind kind, string typeName, string propertyName,
            int spanStart, int spanLength, IReadOnlyList<string> items, string expression, bool twoWay,
            IReadOnlyList<string> scopes)
        {
            Kind = kind;
            TypeName = typeName;
            PropertyName = propertyName;
            SpanStart = spanStart;
            SpanLength = spanLength;
            Items = items;
            Expression = expression;
            TwoWay = twoWay;
            Scopes = scopes;
        }

        internal XnlCompletionContext With(IReadOnlyList<string> items)
            => new XnlCompletionContext(Kind, TypeName, PropertyName, SpanStart, SpanLength, items, Expression, TwoWay, Scopes);
    }
}
