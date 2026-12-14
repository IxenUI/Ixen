using System;
using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlCompletions
    {
        private const char CODE_MARKER = '@';
        private const string ELSE_KEYWORD = "else";

        private enum ScanState
        {
            Text,
            LineComment,
            BlockComment,
            Value,
            Code
        }

        private static readonly string[] NO_ITEMS = new string[0];

        internal static IReadOnlyList<string> ElementTypes => XnlTypes.Names;

        internal static XnlCompletionContext At(string content, int position)
            => At(content, position, XnlTypes.Catalog);

        internal static XnlCompletionContext At(string content, int position, IXnlTypeCatalog catalog)
            => Fill(Locate(content, position), catalog);

        internal static XnlCompletionContext Locate(string content, int position)
        {
            if (content == null || position < 0 || position > content.Length)
            {
                return XnlCompletionContext.None;
            }

            int spanStart = WordStart(content, position);
            int length = position - spanStart;

            ScanState state = Scan(content, spanStart, out bool inBlock, out string typeName);

            if (state == ScanState.LineComment || state == ScanState.BlockComment || state == ScanState.Code)
            {
                return XnlCompletionContext.None;
            }

            if (state == ScanState.Value)
            {
                string property = PropertyBefore(content, spanStart);

                return property == null
                    ? XnlCompletionContext.None
                    : new XnlCompletionContext(XnlCompletionKind.PropertyValue, typeName, property, spanStart, length, NO_ITEMS);
            }

            if (inBlock)
            {
                return new XnlCompletionContext(XnlCompletionKind.PropertyName, typeName, null, spanStart, length, NO_ITEMS);
            }

            return spanStart > 0 && content[spanStart - 1] == '<'
                ? new XnlCompletionContext(XnlCompletionKind.ElementType, null, null, spanStart, length, NO_ITEMS)
                : XnlCompletionContext.None;
        }

        internal static XnlCompletionContext Fill(XnlCompletionContext located, IXnlTypeCatalog catalog)
        {
            IReadOnlyList<string> items;

            switch (located.Kind)
            {
                case XnlCompletionKind.ElementType:
                    items = catalog.ElementTypes;
                    break;

                case XnlCompletionKind.PropertyName:
                    items = catalog.PropertiesOf(located.TypeName);
                    break;

                case XnlCompletionKind.PropertyValue:
                    items = catalog.ValuesOf(located.TypeName, located.PropertyName);
                    break;

                default:
                    return XnlCompletionContext.None;
            }

            if (items == null || items.Count == 0)
            {
                return XnlCompletionContext.None;
            }

            return new XnlCompletionContext(located.Kind, located.TypeName, located.PropertyName,
                located.SpanStart, located.SpanLength, items);
        }

        private static ScanState Scan(string content, int end, out bool inBlock, out string typeName)
        {
            var state = ScanState.Text;
            int index = 0;

            inBlock = false;
            typeName = null;

            while (index < end)
            {
                char c = content[index];

                switch (state)
                {
                    case ScanState.LineComment:
                        if (c == '\r' || c == '\n')
                        {
                            state = ScanState.Text;
                        }

                        index++;
                        continue;

                    case ScanState.BlockComment:
                        if (c == '*' && index + 1 < content.Length && content[index + 1] == '/')
                        {
                            state = ScanState.Text;
                            index += 2;
                            continue;
                        }

                        index++;
                        continue;

                    case ScanState.Value:
                        if (c == '\\' && index + 1 < end && XnlTokenizer.IsEscaped(content[index + 1]))
                        {
                            index += 2;
                            continue;
                        }

                        if (c == XnlExpressions.OPEN && index + 1 < end && content[index + 1] == XnlExpressions.OPEN)
                        {
                            index += 2;
                            continue;
                        }

                        if (c == XnlExpressions.OPEN)
                        {
                            int close = XnlExpressions.End(content, index, end);

                            if (close < 0)
                            {
                                return ScanState.Code;
                            }

                            index = close + 1;
                            continue;
                        }

                        if (c == '"' || c == '\r' || c == '\n')
                        {
                            state = ScanState.Text;
                        }

                        index++;
                        continue;
                }

                if (c == '/' && index + 1 < content.Length && content[index + 1] == '/')
                {
                    state = ScanState.LineComment;
                    index += 2;
                    continue;
                }

                if (c == '/' && index + 1 < content.Length && content[index + 1] == '*')
                {
                    state = ScanState.BlockComment;
                    index += 2;
                    continue;
                }

                if (c == CODE_MARKER)
                {
                    index = SkipCodeRegion(content, index, end);
                    continue;
                }

                if (XnlExpressions.Opens(c) && FollowsPropertyEqual(content, index))
                {
                    int close = XnlExpressions.End(content, index, end);

                    if (close < 0)
                    {
                        return ScanState.Code;
                    }

                    index = close + 1;
                    continue;
                }

                if (c == '"')
                {
                    state = ScanState.Value;
                }
                else if (c == '{')
                {
                    inBlock = true;
                    typeName = TypeBefore(content, index);
                }
                else if (c == '}')
                {
                    inBlock = false;
                    typeName = null;
                }

                index++;
            }

            return state;
        }

        private static bool FollowsPropertyEqual(string content, int index)
        {
            int cursor = index - 1;

            while (cursor >= 0 && (content[cursor] == ' ' || content[cursor] == '\t'))
            {
                cursor--;
            }

            return cursor >= 0 && content[cursor] == ':';
        }

        private static int SkipCodeRegion(string content, int marker, int end)
        {
            if (marker + 1 < content.Length && content[marker + 1] == '}')
            {
                return SkipElseClause(content, marker + 2, end);
            }

            int index = marker + 1;
            int depth = 0;

            while (index < end)
            {
                char c = content[index];

                if (c == '"' || c == '\'')
                {
                    index = SkipCodeLiteral(content, index, end);
                    continue;
                }

                if (depth == 0 && (c == '{' || c == ';'))
                {
                    return index + 1;
                }

                if (c == '(')
                {
                    depth++;
                }
                else if (c == ')')
                {
                    depth--;
                }

                index++;
            }

            return end;
        }

        private static int SkipElseClause(string content, int after, int end)
        {
            int index = after;

            while (index < end && char.IsWhiteSpace(content[index]))
            {
                index++;
            }

            int start = index;

            while (index < end && char.IsLetter(content[index]))
            {
                index++;
            }

            if (index - start != ELSE_KEYWORD.Length
                || string.CompareOrdinal(content, start, ELSE_KEYWORD, 0, ELSE_KEYWORD.Length) != 0)
            {
                return after;
            }

            int depth = 0;

            while (index < end)
            {
                char c = content[index];

                if (c == '"' || c == '\'')
                {
                    index = SkipCodeLiteral(content, index, end);
                    continue;
                }

                if (depth == 0 && c == '{')
                {
                    return index + 1;
                }

                if (c == '(')
                {
                    depth++;
                }
                else if (c == ')')
                {
                    depth--;
                }

                index++;
            }

            return end;
        }

        private static int SkipCodeLiteral(string content, int start, int end)
        {
            char quote = content[start];
            int index = start + 1;

            while (index < end)
            {
                if (content[index] == '\\')
                {
                    index += 2;
                    continue;
                }

                if (content[index] == quote)
                {
                    return index + 1;
                }

                index++;
            }

            return end;
        }

        private static string TypeBefore(string content, int brace)
        {
            int end = brace;

            while (end > 0 && char.IsWhiteSpace(content[end - 1]))
            {
                end--;
            }

            if (end == 0 || content[end - 1] != '>')
            {
                return null;
            }

            int open = content.LastIndexOf('<', end - 1);

            return open < 0 ? null : content.Substring(open + 1, end - open - 2);
        }

        private static string PropertyBefore(string content, int spanStart)
        {
            int cursor = spanStart - 1;

            while (cursor >= 0 && content[cursor] != ':')
            {
                if (content[cursor] == '{' || content[cursor] == '\r' || content[cursor] == '\n')
                {
                    return null;
                }

                cursor--;
            }

            if (cursor < 0)
            {
                return null;
            }

            int end = cursor;

            while (end > 0 && char.IsWhiteSpace(content[end - 1]))
            {
                end--;
            }

            int start = end;

            while (start > 0 && IsWordChar(content[start - 1]))
            {
                start--;
            }

            return start == end ? null : content.Substring(start, end - start);
        }

        private static int WordStart(string content, int position)
        {
            int cursor = position;

            while (cursor > 0 && IsWordChar(content[cursor - 1]))
            {
                cursor--;
            }

            return cursor;
        }

        private static bool IsWordChar(char c)
            => char.IsLetterOrDigit(c) || c == '-' || c == '_';
    }
}
