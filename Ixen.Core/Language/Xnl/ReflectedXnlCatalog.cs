using System;
using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal sealed class ReflectedXnlCatalog : IXnlTypeCatalog
    {
        internal static readonly ReflectedXnlCatalog Instance = new ReflectedXnlCatalog();

        private ReflectedXnlCatalog()
        {
        }

        public IReadOnlyList<string> ElementTypes => XnlTypes.Names;

        public IReadOnlyList<string> PropertiesOf(string typeName)
        {
            Type type = XnlTypes.Find(typeName);

            return type == null ? XnlTypes.UniversalProperties : XnlTypes.PropertiesOf(type);
        }

        public IReadOnlyList<string> ValuesOf(string typeName, string propertyName)
            => XnlTypes.ValuesOf(XnlTypes.Find(typeName), propertyName);
    }
}
