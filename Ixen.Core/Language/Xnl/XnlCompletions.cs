using System;
using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlCompletions
    {
        private const char CODE_MARKER = '@';
        private const string ELSE_KEYWORD = "else";
        private const string FOREACH_KEYWORD = "foreach";
        private const string IF_KEYWORD = "if";
        private const string IN_KEYWORD = "in";
        private const string KEY_KEYWORD = "key";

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
            var scopes = new XnlScopes();

            ScanState state = Scan(content, spanStart, scopes, out bool inBlock, out string typeName,
                out int valueStart, out int codeStart);

            if (state == ScanState.Code)
            {
                return Binding(content, position, typeName, valueStart, codeStart, scopes);
            }

            if (state == ScanState.LineComment || state == ScanState.BlockComment)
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

        private static ScanState Scan(string content, int end, XnlScopes scopes, out bool inBlock, out string typeName,
            out int valueStart, out int codeStart)
        {
            var state = ScanState.Text;
            int index = 0;

            inBlock = false;
            typeName = null;
            valueStart = -1;
            codeStart = -1;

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

                        if (c == XnlExpressions.OPEN || (c == XnlExpressions.TWO_WAY_OPEN && index == valueStart + 1))
                        {
                            int close = XnlExpressions.End(content, index, end);

                            if (close < 0)
                            {
                                codeStart = index;
                                return ScanState.Code;
                            }

                            index = close + 1;
                            continue;
                        }

                        if (c == '"' || c == '\r' || c == '\n')
                        {
                            state = ScanState.Text;
                            valueStart = -1;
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
                    index = Region(content, index, end, scopes);
                    continue;
                }

                if (XnlExpressions.Opens(c) && FollowsPropertyEqual(content, index))
                {
                    int close = XnlExpressions.End(content, index, end);

                    if (close < 0)
                    {
                        codeStart = index;
                        return ScanState.Code;
                    }

                    index = close + 1;
                    continue;
                }

                if (c == '"')
                {
                    state = ScanState.Value;
                    valueStart = index;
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

        private static XnlCompletionContext Binding(string content, int position, string typeName, int valueStart,
            int codeStart, XnlScopes scopes)
        {
            if (XnlExpressions.InLiteral(content, codeStart, position))
            {
                return XnlCompletionContext.None;
            }

            string property = PropertyBefore(content, valueStart >= 0 ? valueStart : codeStart);

            if (property == null)
            {
                return XnlCompletionContext.None;
            }

            int start = position;

            while (start > codeStart + 1 && (char.IsLetterOrDigit(content[start - 1]) || content[start - 1] == '_'))
            {
                start--;
            }

            return new XnlCompletionContext(XnlCompletionKind.Binding, typeName, property, start, position - start,
                NO_ITEMS, content.Substring(codeStart + 1, position - codeStart - 1),
                content[codeStart] == XnlExpressions.TWO_WAY_OPEN, scopes.Lines);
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

        private static int Region(string content, int marker, int end, XnlScopes scopes)
        {
            if (marker + 1 < content.Length && content[marker + 1] == '}')
            {
                scopes.Close();

                int after = SkipElseClause(content, marker + 2, end, out bool opened);

                if (opened)
                {
                    scopes.Open(ELSE_KEYWORD);
                }

                return after;
            }

            int next = SkipCodeRegion(content, marker, end, out char terminator);
            string header = terminator == '\0' ? null : content.Substring(marker + 1, next - marker - 2);

            if (terminator == '{')
            {
                scopes.Open(header);
            }
            else if (terminator == ';')
            {
                scopes.Declare(header);
            }

            return next;
        }

        internal static XnlCompletionContext InHeader(string content, int position)
        {
            if (content == null || position < 0 || position > content.Length)
            {
                return XnlCompletionContext.None;
            }

            int lineStart = position == 0 ? 0 : content.LastIndexOf('\n', position - 1) + 1;
            int marker = content.IndexOf(CODE_MARKER, lineStart);

            if (marker < 0 || marker >= position)
            {
                return XnlCompletionContext.None;
            }

            var scopes = new XnlScopes();

            if (Scan(content, marker, scopes, out bool _, out string _, out int _, out int _) != ScanState.Text)
            {
                return XnlCompletionContext.None;
            }

            int next = SkipCodeRegion(content, marker, content.Length, out char terminator);

            if (terminator == '\0' || position >= next)
            {
                return XnlCompletionContext.None;
            }

            int headerStart = marker + 1;
            string header = content.Substring(headerStart, next - headerStart - 1);
            int start = position;
            int end = position;

            while (start > headerStart && IsIdentifierChar(content[start - 1]))
            {
                start--;
            }

            while (end < next - 1 && IsIdentifierChar(content[end]))
            {
                end++;
            }

            if (end == start || XnlExpressions.InLiteral(content, headerStart - 1, start))
            {
                return XnlCompletionContext.None;
            }

            foreach (int[] range in HeaderExpressions(header, terminator))
            {
                int from = headerStart + range[0];
                int to = headerStart + range[1];

                if (start < from || end > to)
                {
                    continue;
                }

                if (range[2] == 1)
                {
                    scopes.Open(header);
                }

                return new XnlCompletionContext(XnlCompletionKind.Binding, null, null, start, end - start, NO_ITEMS,
                    content.Substring(from, end - from), false, scopes.Lines);
            }

            return XnlCompletionContext.None;
        }

        private static List<int[]> HeaderExpressions(string header, char terminator)
        {
            var ranges = new List<int[]>();

            if (terminator == ';')
            {
                int equals = header.IndexOf('=');

                if (equals >= 0)
                {
                    ranges.Add(new[] { equals + 1, header.Length, 0 });
                }

                return ranges;
            }

            string trimmed = header.TrimStart();
            int offset = header.Length - trimmed.Length;
            bool isForEach = StartsWithWord(trimmed, FOREACH_KEYWORD);

            if (!isForEach && !StartsWithWord(trimmed, IF_KEYWORD))
            {
                return ranges;
            }

            int open = header.IndexOf('(', offset);
            int close = open < 0 ? -1 : MatchingParen(header, open);

            if (close < 0)
            {
                return ranges;
            }

            if (!isForEach)
            {
                ranges.Add(new[] { open + 1, close, 0 });
                return ranges;
            }

            int inAt = InKeyword(header, open + 1, close);

            if (inAt < 0)
            {
                return ranges;
            }

            ranges.Add(new[] { inAt + IN_KEYWORD.Length, close, 0 });

            int keyOpen = header.IndexOf('(', close + 1);
            int keyClose = keyOpen < 0 ? -1 : MatchingParen(header, keyOpen);

            if (keyClose > 0 && header.Substring(close + 1, keyOpen - close - 1).Trim() == KEY_KEYWORD)
            {
                ranges.Add(new[] { keyOpen + 1, keyClose, 1 });
            }

            return ranges;
        }

        private static int MatchingParen(string text, int open)
        {
            int depth = 0;

            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '"' || c == '\'')
                {
                    int literal = XnlExpressions.LiteralEnd(text, i, text.Length);

                    if (literal < 0)
                    {
                        return -1;
                    }

                    i = literal;
                    continue;
                }

                if (c == '(')
                {
                    depth++;
                }
                else if (c == ')' && --depth == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int InKeyword(string text, int from, int to)
        {
            for (int i = from; i + IN_KEYWORD.Length <= to; i++)
            {
                if (string.CompareOrdinal(text, i, IN_KEYWORD, 0, IN_KEYWORD.Length) == 0
                    && (i == 0 || !IsIdentifierChar(text[i - 1]))
                    && (i + IN_KEYWORD.Length >= text.Length || !IsIdentifierChar(text[i + IN_KEYWORD.Length])))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool StartsWithWord(string text, string word)
            => text.StartsWith(word, StringComparison.Ordinal)
                && (text.Length == word.Length || !IsIdentifierChar(text[word.Length]));

        private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static int SkipCodeRegion(string content, int marker, int end, out char terminator)
        {
            int index = marker + 1;
            int depth = 0;

            terminator = '\0';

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
                    terminator = c;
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

        private static int SkipElseClause(string content, int after, int end, out bool opened)
        {
            int index = after;

            opened = false;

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
                    opened = true;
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
