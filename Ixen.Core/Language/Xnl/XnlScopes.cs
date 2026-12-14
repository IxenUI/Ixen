using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal sealed class XnlScopes
    {
        internal const string BLOCK = "{";

        private const string FOREACH = "foreach";
        private const string FOR = "for";
        private const string IF = "if";
        private const string KEY = "key";

        private readonly List<string> _lines = new List<string>();
        private readonly Stack<int> _opened = new Stack<int>();

        internal IReadOnlyList<string> Lines => _lines.ToArray();

        internal void Open(string header)
        {
            _opened.Push(_lines.Count);
            _lines.Add(Opener(header.Trim()));
        }

        internal void Declare(string declaration)
        {
            _lines.Add(declaration.Trim() + ";");
        }

        internal void Close()
        {
            if (_opened.Count == 0)
            {
                return;
            }

            int at = _opened.Pop();
            _lines.RemoveRange(at, _lines.Count - at);
        }

        private static string Opener(string header)
        {
            string keyword = Keyword(header);

            if (keyword == FOREACH)
            {
                return WithoutKey(header) + " " + BLOCK;
            }

            if (keyword == FOR || keyword == IF)
            {
                return header + " " + BLOCK;
            }

            return BLOCK;
        }

        private static string Keyword(string header)
        {
            int end = 0;

            while (end < header.Length && char.IsLetter(header[end]))
            {
                end++;
            }

            return header.Substring(0, end);
        }

        private static string WithoutKey(string header)
        {
            int open = header.IndexOf('(');

            if (open < 0)
            {
                return header;
            }

            int depth = 0;

            for (int i = open; i < header.Length; i++)
            {
                if (header[i] == '"' || header[i] == '\'')
                {
                    int end = XnlExpressions.LiteralEnd(header, i, header.Length);

                    if (end < 0)
                    {
                        return header;
                    }

                    i = end;
                    continue;
                }

                if (header[i] == '(')
                {
                    depth++;
                }
                else if (header[i] == ')' && --depth == 0)
                {
                    string rest = header.Substring(i + 1).TrimStart();

                    return rest.StartsWith(KEY) ? header.Substring(0, i + 1) : header;
                }
            }

            return header;
        }
    }
}
