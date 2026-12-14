using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal sealed class XnlBindingSite
    {
        internal XnlNode Node { get; set; }
        internal XnlNodeParameter Parameter { get; set; }
        internal int Start { get; set; }
        internal string Expression { get; set; }
        internal bool TwoWay { get; set; }
        internal bool Whole { get; set; }
        internal IReadOnlyList<string> Scopes { get; set; }
    }
}
