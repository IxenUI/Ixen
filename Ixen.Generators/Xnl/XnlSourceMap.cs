using Ixen.Core.Language.Xnl;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ixen.Generators.Xnl
{
    internal sealed class XnlSourceMap
    {
        private const string RESTORE = "\n#line default\n";

        private readonly string _path;
        private readonly string _content;
        private readonly List<int> _lineStarts = new List<int>();

        internal XnlSourceMap(string path, string content, bool enabled)
        {
            _path = path;
            _content = content ?? string.Empty;
            Enabled = enabled && !string.IsNullOrEmpty(path) && path.IndexOf('"') < 0;

            _lineStarts.Add(0);

            for (int i = 0; i < _content.Length; i++)
            {
                if (_content[i] == '\n')
                {
                    _lineStarts.Add(i + 1);
                }
            }
        }

        internal bool Enabled { get; }

        internal string Qualify(string expression, int start, HashSet<string> memberNames,
            string prefix = XnlBindings.MODEL_PARAMETER)
        {
            if (!Enabled || start < 0 || string.IsNullOrEmpty(expression) || start + expression.Length > _content.Length)
            {
                return XnlBindings.Qualify(expression, memberNames, prefix);
            }

            var sb = new StringBuilder();

            foreach (XnlSegment segment in XnlExpressions.Segments(expression, XnlBindings.QualifierOf(memberNames, prefix)))
            {
                Directive(sb, start + segment.Origin, segment.SourceLength, segment.Lead);
                sb.Append(segment.Text);
            }

            return sb.Append(RESTORE).ToString();
        }

        internal string Around(string code, int start, int length, int lead)
        {
            if (!Enabled || start < 0 || start + length > _content.Length)
            {
                return code;
            }

            var sb = new StringBuilder();

            Directive(sb, start, length, lead);

            return sb.Append(code).Append(RESTORE).ToString();
        }

        internal int Find(string text, int from)
        {
            if (string.IsNullOrEmpty(text) || from < 0 || from >= _content.Length)
            {
                return -1;
            }

            int end = _content.IndexOf('\n', from);
            int found = _content.IndexOf(text, from, StringComparison.Ordinal);

            return found < 0 || (end >= 0 && found > end) ? -1 : found;
        }

        internal int[] Starts(XnlNodeParameter parameter, List<BindingPart> parts)
        {
            var starts = new int[parts.Count];
            List<XnlBindingSite> sites = XnlBindingSites.Of(_content, parameter);
            int site = 0;

            for (int i = 0; i < parts.Count; i++)
            {
                starts[i] = -1;

                if (!parts[i].IsExpression || site >= sites.Count)
                {
                    continue;
                }

                XnlBindingSite found = sites[site++];
                int within = found.Expression.IndexOf(parts[i].Text, StringComparison.Ordinal);

                if (within >= 0 && found.Expression.Trim() == parts[i].Text.Trim())
                {
                    starts[i] = found.Start + within;
                }
            }

            return starts;
        }

        private void Directive(StringBuilder sb, int offset, int length, int column)
        {
            Position(offset, out int line, out int character);
            Position(offset + Math.Max(length, 1), out int endLine, out int endCharacter);

            sb.Append("\n#line (")
                .Append(line.ToString(CultureInfo.InvariantCulture)).Append(", ")
                .Append(character.ToString(CultureInfo.InvariantCulture)).Append(") - (")
                .Append(endLine.ToString(CultureInfo.InvariantCulture)).Append(", ")
                .Append(endCharacter.ToString(CultureInfo.InvariantCulture)).Append(") ");

            if (column > 0)
            {
                sb.Append(column.ToString(CultureInfo.InvariantCulture)).Append(' ');
            }

            sb.Append('"').Append(_path).Append("\"\n");
        }

        private void Position(int offset, out int line, out int character)
        {
            int index = _lineStarts.BinarySearch(offset);

            if (index < 0)
            {
                index = ~index - 1;
            }

            line = index + 1;
            character = offset - _lineStarts[index] + 1;
        }
    }
}
