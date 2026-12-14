using System;
using System.Collections.Generic;
using System.Text;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlExpressions
    {
        internal const char OPEN = '{';
        internal const char CLOSE = '}';
        internal const char TWO_WAY_OPEN = '[';
        internal const char TWO_WAY_CLOSE = ']';

        private static readonly HashSet<string> _keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "and", "as", "await", "base", "bool", "byte", "char", "checked", "decimal", "default",
            "double", "false", "float", "in", "int", "is", "long", "nameof", "new", "not", "null",
            "object", "or", "out", "ref", "sizeof", "static", "string", "switch", "this", "true",
            "typeof", "unchecked", "var", "when", "with"
        };

        internal static bool Opens(char c) => c == OPEN || c == TWO_WAY_OPEN;

        internal static int End(string text, int open) => End(text, open, text.Length);

        internal static int End(string text, int open, int limit)
        {
            char opener = text[open];
            char closer = opener == TWO_WAY_OPEN ? TWO_WAY_CLOSE : CLOSE;
            int depth = 0;

            for (int i = open + 1; i < limit; i++)
            {
                char c = text[i];

                if (c == '\r' || c == '\n')
                {
                    return -1;
                }

                if (c == '"' || c == '\'')
                {
                    i = LiteralEnd(text, i, limit);

                    if (i < 0)
                    {
                        return -1;
                    }

                    continue;
                }

                if (c == opener)
                {
                    depth++;
                }
                else if (c == closer)
                {
                    if (depth == 0)
                    {
                        return i;
                    }

                    depth--;
                }
            }

            return -1;
        }

        internal static int LiteralEnd(string text, int quote, int limit)
        {
            char mark = text[quote];
            bool verbatim = mark == '"' && IsVerbatim(text, quote);

            for (int i = quote + 1; i < limit; i++)
            {
                char c = text[i];

                if (c == '\r' || c == '\n')
                {
                    return -1;
                }

                if (verbatim)
                {
                    if (c != '"')
                    {
                        continue;
                    }

                    if (i + 1 < limit && text[i + 1] == '"')
                    {
                        i++;
                        continue;
                    }

                    return i;
                }

                if (c == '\\')
                {
                    i++;
                    continue;
                }

                if (c == mark)
                {
                    return i;
                }
            }

            return -1;
        }

        internal static XnlCall CallAt(string expression)
        {
            if (string.IsNullOrEmpty(expression))
            {
                return null;
            }

            var openers = new List<int>();
            var commas = new List<int>();

            for (int i = 0; i < expression.Length; i++)
            {
                char c = expression[i];

                if (c == '"' || c == '\'')
                {
                    int end = LiteralEnd(expression, i, expression.Length);

                    if (end < 0)
                    {
                        break;
                    }

                    i = end;
                    continue;
                }

                if (c == '(' || c == '[' || c == '{')
                {
                    openers.Add(i);
                    commas.Add(0);
                }
                else if ((c == ')' || c == ']' || c == '}') && openers.Count > 0)
                {
                    openers.RemoveAt(openers.Count - 1);
                    commas.RemoveAt(commas.Count - 1);
                }
                else if (c == ',' && commas.Count > 0)
                {
                    commas[commas.Count - 1]++;
                }
            }

            for (int level = openers.Count - 1; level >= 0; level--)
            {
                int open = openers[level];

                if (expression[open] != '(')
                {
                    continue;
                }

                int end = open;

                while (end > 0 && char.IsWhiteSpace(expression[end - 1]))
                {
                    end--;
                }

                int start = end;

                while (start > 0 && IsIdentifierPart(expression[start - 1]))
                {
                    start--;
                }

                if (start == end || !IsIdentifierStart(expression[start]))
                {
                    return null;
                }

                return new XnlCall(expression.Substring(start, end - start), start, open, commas[level]);
            }

            return null;
        }

        internal static bool InLiteral(string text, int open, int limit)
        {
            for (int i = open + 1; i < limit; i++)
            {
                char c = text[i];

                if (c == '"' || c == '\'')
                {
                    i = LiteralEnd(text, i, limit);

                    if (i < 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal static string Qualify(string expression, Func<string, string> qualifierOf)
            => Qualify(expression, qualifierOf, null);

        internal static string Qualify(string expression, Func<string, string> qualifierOf, List<int> origins)
        {
            if (string.IsNullOrEmpty(expression))
            {
                return expression;
            }

            var sb = new StringBuilder();
            int index = 0;
            bool memberAccess = false;

            while (index < expression.Length)
            {
                char c = expression[index];

                if (c == '"' || c == '\'')
                {
                    int end = QualifiedLiteralEnd(expression, index);
                    sb.Append(expression, index, end - index + 1);
                    Track(origins, index, end - index + 1, true);
                    index = end + 1;
                    memberAccess = false;
                    continue;
                }

                if (!IsIdentifierStart(c))
                {
                    if (c == '.')
                    {
                        memberAccess = true;
                    }
                    else if (!char.IsWhiteSpace(c))
                    {
                        memberAccess = false;
                    }

                    sb.Append(c);
                    Track(origins, index, 1, true);
                    index++;
                    continue;
                }

                int start = index;

                while (index < expression.Length && IsIdentifierPart(expression[index]))
                {
                    index++;
                }

                string identifier = expression.Substring(start, index - start);
                string qualifier = memberAccess ? null : qualifierOf(identifier);

                if (qualifier != null)
                {
                    sb.Append(qualifier).Append('.');
                    Track(origins, start, qualifier.Length + 1, false);
                }

                sb.Append(identifier);
                Track(origins, start, identifier.Length, true);
                memberAccess = false;
            }

            return sb.ToString();
        }

        internal static List<XnlSegment> Segments(string expression, Func<string, string> qualifierOf)
        {
            var segments = new List<XnlSegment>();
            var origins = new List<int>();
            string qualified = Qualify(expression, qualifierOf, origins);

            if (string.IsNullOrEmpty(qualified))
            {
                return segments;
            }

            int begin = 0;

            for (int i = 1; i <= qualified.Length; i++)
            {
                bool inserted = i + 1 < qualified.Length && origins[i] == origins[i + 1] && origins[i - 1] != origins[i];

                if (i < qualified.Length && !inserted)
                {
                    continue;
                }

                int lead = 0;

                while (begin + lead + 1 < i && origins[begin + lead] == origins[begin + lead + 1])
                {
                    lead++;
                }

                segments.Add(new XnlSegment(qualified.Substring(begin, i - begin), origins[begin + lead], lead));
                begin = i;
            }

            return segments;
        }

        private static void Track(List<int> origins, int from, int count, bool advancing)
        {
            if (origins == null)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                origins.Add(advancing ? from + i : from);
            }
        }

        private static int QualifiedLiteralEnd(string value, int start)
        {
            char quote = value[start];

            for (int i = start + 1; i < value.Length; i++)
            {
                if (value[i] == '\\')
                {
                    i++;
                    continue;
                }

                if (value[i] == quote)
                {
                    return i;
                }
            }

            return value.Length - 1;
        }

        private static bool IsVerbatim(string text, int quote)
        {
            int at = quote - 1;

            if (at >= 0 && text[at] == '$')
            {
                at--;
            }

            if (at >= 0 && text[at] == '@')
            {
                return true;
            }

            return quote >= 2 && text[quote - 1] == '$' && text[quote - 2] == '@';
        }

        internal static List<XnlValueSpan> Spans(string text, int start, int length)
        {
            var spans = new List<XnlValueSpan>();
            int end = Math.Min(text.Length, start + length);

            if (TwoWay(text, start, end, spans))
            {
                return spans;
            }

            int textStart = start;
            int i = start;

            while (i < end)
            {
                char c = text[i];

                if ((c == OPEN || c == CLOSE) && i + 1 < end && text[i + 1] == c)
                {
                    i += 2;
                    continue;
                }

                if (c == '\\' && i + 1 < end && XnlTokenizer.IsEscaped(text[i + 1]))
                {
                    i += 2;
                    continue;
                }

                if (c == OPEN)
                {
                    int close = End(text, i, end);

                    if (close > 0)
                    {
                        AddText(spans, textStart, i);
                        spans.Add(new XnlValueSpan(i, 1, XnlValueSpanKind.Delimiter));
                        Code(text, i + 1, close, spans);
                        spans.Add(new XnlValueSpan(close, 1, XnlValueSpanKind.Delimiter));
                        i = close + 1;
                        textStart = i;
                        continue;
                    }
                }

                i++;
            }

            AddText(spans, textStart, end);

            return spans;
        }

        private static bool TwoWay(string text, int start, int end, List<XnlValueSpan> spans)
        {
            int first = start;
            int last = end - 1;

            while (first < end && char.IsWhiteSpace(text[first]))
            {
                first++;
            }

            while (last > first && char.IsWhiteSpace(text[last]))
            {
                last--;
            }

            if (first >= last || text[first] != TWO_WAY_OPEN || text[first + 1] == TWO_WAY_OPEN
                || End(text, first, end) != last)
            {
                return false;
            }

            spans.Add(new XnlValueSpan(first, 1, XnlValueSpanKind.Delimiter));
            Code(text, first + 1, last, spans);
            spans.Add(new XnlValueSpan(last, 1, XnlValueSpanKind.Delimiter));

            return true;
        }

        private static void AddText(List<XnlValueSpan> spans, int from, int to)
        {
            if (to > from)
            {
                spans.Add(new XnlValueSpan(from, to - from, XnlValueSpanKind.Text));
            }
        }

        private static void Code(string text, int from, int to, List<XnlValueSpan> spans)
        {
            int i = from;

            while (i < to)
            {
                char c = text[i];
                int quote = QuoteAt(text, i, to);

                if (quote >= 0)
                {
                    int close = LiteralEnd(text, quote, to);
                    int stop = close < 0 ? to : close + 1;

                    spans.Add(new XnlValueSpan(i, stop - i, XnlValueSpanKind.String));
                    i = stop;
                    continue;
                }

                if (char.IsDigit(c))
                {
                    int number = i;

                    while (i < to && (char.IsLetterOrDigit(text[i]) || text[i] == '.' || text[i] == '_'))
                    {
                        i++;
                    }

                    spans.Add(new XnlValueSpan(number, i - number, XnlValueSpanKind.Number));
                    continue;
                }

                if (IsIdentifierStart(c) || (c == '@' && i + 1 < to && IsIdentifierStart(text[i + 1])))
                {
                    int word = i;

                    i++;

                    while (i < to && IsIdentifierPart(text[i]))
                    {
                        i++;
                    }

                    spans.Add(new XnlValueSpan(word, i - word, KindOf(text, word, i, to)));
                    continue;
                }

                i++;
            }
        }

        private static int QuoteAt(string text, int at, int to)
        {
            int i = at;

            while (i < to && i - at < 2 && (text[i] == '@' || text[i] == '$'))
            {
                i++;
            }

            if (i >= to)
            {
                return -1;
            }

            if (text[i] == '"' || (i == at && text[i] == '\''))
            {
                return i;
            }

            return -1;
        }

        private static XnlValueSpanKind KindOf(string text, int start, int end, int to)
        {
            if (_keywords.Contains(text.Substring(start, end - start)))
            {
                return XnlValueSpanKind.Keyword;
            }

            int next = end;

            while (next < to && char.IsWhiteSpace(text[next]))
            {
                next++;
            }

            return next < to && text[next] == '(' ? XnlValueSpanKind.Method : XnlValueSpanKind.Identifier;
        }

        private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';

        private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';
    }
}
