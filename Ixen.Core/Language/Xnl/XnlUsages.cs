using Ixen.Core.Language.Xns;
using System;
using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlUsages
    {
        internal static XnlLocation SelectorAt(string content, int position)
        {
            if (content == null || position < 0 || position > content.Length)
            {
                return XnlLocation.None;
            }

            foreach (XnsToken token in new XnsSource(content).Tokenize())
            {
                if (token.Type != XnsTokenType.ClassName || position < token.Index || position > token.Index + token.Length)
                {
                    continue;
                }

                int end = token.Index + token.Length;
                int start = position;

                while (start > token.Index && IsNamePart(content[start - 1]))
                {
                    start--;
                }

                int stop = position;

                while (stop < end && IsNamePart(content[stop]))
                {
                    stop++;
                }

                if (stop == start || !char.IsLetter(content[start]) && content[start] != '_')
                {
                    return XnlLocation.None;
                }

                char before = start > token.Index ? content[start - 1] : ' ';
                string name = content.Substring(start, stop - start);

                switch (before)
                {
                    case '.':
                        return new XnlLocation(XnlLocationKind.ClassName, name, null, start, stop - start, null);

                    case '#':
                        return new XnlLocation(XnlLocationKind.ElementType, name, null, start, stop - start, null);

                    case ':':
                    case '@':
                        return XnlLocation.None;

                    default:
                        return new XnlLocation(XnlLocationKind.ElementName, name, null, start, stop - start, null);
                }
            }

            return XnlLocation.None;
        }

        internal static List<XnlLocation> In(string content, XnlLocation selector)
        {
            var found = new List<XnlLocation>();

            if (content == null || selector == null || selector.Kind == XnlLocationKind.None)
            {
                return found;
            }

            string property = null;

            foreach (XnlToken token in new XnlSource(content).Tokenize())
            {
                switch (token.Type)
                {
                    case XnlTokenType.ElementName:
                        if (selector.Kind == XnlLocationKind.ElementName && token.Content == selector.Name)
                        {
                            found.Add(Found(selector, token.Index, token.Length));
                        }
                        break;

                    case XnlTokenType.ElementTypeName:
                        if (selector.Kind == XnlLocationKind.ElementType && token.Content == selector.Name)
                        {
                            found.Add(Found(selector, token.Index, token.Length));
                        }
                        break;

                    case XnlTokenType.PropertyName:
                        property = token.Content;
                        break;

                    case XnlTokenType.PropertyValue:
                        if (selector.Kind == XnlLocationKind.ClassName
                            && string.Equals(property, XnlTypes.CLASS_PROPERTY, StringComparison.Ordinal))
                        {
                            Words(content, token.Index, token.Index + token.Length, selector, found);
                        }
                        break;
                }
            }

            return found;
        }

        private static void Words(string content, int from, int to, XnlLocation selector, List<XnlLocation> found)
        {
            int index = from;

            while (index < to)
            {
                char c = content[index];

                if (XnlExpressions.Opens(c))
                {
                    int close = XnlExpressions.End(content, index, to);

                    if (close < 0)
                    {
                        return;
                    }

                    index = close + 1;
                    continue;
                }

                if (!IsNamePart(c))
                {
                    index++;
                    continue;
                }

                int start = index;

                while (index < to && IsNamePart(content[index]))
                {
                    index++;
                }

                if (index - start == selector.Name.Length
                    && string.CompareOrdinal(content, start, selector.Name, 0, selector.Name.Length) == 0)
                {
                    found.Add(Found(selector, start, index - start));
                }
            }
        }

        private static XnlLocation Found(XnlLocation selector, int start, int length)
            => new XnlLocation(selector.Kind, selector.Name, null, start, length, null);

        private static bool IsNamePart(char c) => char.IsLetterOrDigit(c) || c == '-' || c == '_';
    }
}
