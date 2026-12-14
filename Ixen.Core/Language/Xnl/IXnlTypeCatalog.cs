using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal interface IXnlTypeCatalog
    {
        IReadOnlyList<string> ElementTypes { get; }

        IReadOnlyList<string> PropertiesOf(string typeName);

        IReadOnlyList<string> ValuesOf(string typeName, string propertyName);
    }
}
