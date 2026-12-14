using System.Collections.Generic;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlBindingSites
    {
        internal static List<XnlBindingSite> In(string content, XnlNode root)
        {
            var sites = new List<XnlBindingSite>();

            if (content != null && root != null)
            {
                Walk(content, root, new XnlScopes(), sites);
            }

            return sites;
        }

        internal static List<XnlBindingSite> Of(string content, XnlNodeParameter parameter)
        {
            var sites = new List<XnlBindingSite>();

            if (content != null && parameter != null)
            {
                Collect(content, null, parameter, new XnlScopes(), sites);
            }

            return sites;
        }

        private static void Walk(string content, XnlNode node, XnlScopes scopes, List<XnlBindingSite> sites)
        {
            if (!node.IsCode)
            {
                foreach (XnlNodeParameter parameter in node.Properties)
                {
                    Collect(content, node, parameter, scopes, sites);
                }
            }

            foreach (XnlNode child in node.Children)
            {
                if (child.IsStatement)
                {
                    scopes.Declare(child.Code);
                    continue;
                }

                if (child.IsRegion)
                {
                    scopes.Open(child.Code);
                    Walk(content, child, scopes, sites);
                    scopes.Close();
                    continue;
                }

                Walk(content, child, scopes, sites);
            }
        }

        private static void Collect(string content, XnlNode node, XnlNodeParameter parameter, XnlScopes scopes,
            List<XnlBindingSite> sites)
        {
            int start = parameter.ValueIndex;

            if (parameter.Value == null || start < 0 || start >= content.Length)
            {
                return;
            }

            bool quoted = start > 0 && content[start - 1] == '"';

            if (!quoted)
            {
                if (XnlExpressions.Opens(content[start]))
                {
                    Add(content, node, parameter, scopes, sites, start, XnlExpressions.End(content, start), true);
                }

                return;
            }

            if (content[start] == XnlExpressions.TWO_WAY_OPEN
                && (start + 1 >= content.Length || content[start + 1] != XnlExpressions.TWO_WAY_OPEN))
            {
                int close = XnlExpressions.End(content, start);

                if (close >= 0 && close + 1 < content.Length && content[close + 1] == '"')
                {
                    Add(content, node, parameter, scopes, sites, start, close, true);
                }

                return;
            }

            var found = new List<int[]>();
            int index = start;
            bool other = false;

            while (index < content.Length && content[index] != '"' && content[index] != '\r' && content[index] != '\n')
            {
                char c = content[index];

                if (c == '\\' && index + 1 < content.Length)
                {
                    index += 2;
                    other = true;
                    continue;
                }

                if (c == XnlExpressions.OPEN && index + 1 < content.Length && content[index + 1] == XnlExpressions.OPEN)
                {
                    index += 2;
                    other = true;
                    continue;
                }

                if (c == XnlExpressions.OPEN)
                {
                    int close = XnlExpressions.End(content, index);

                    if (close > index)
                    {
                        found.Add(new[] { index, close });
                        index = close + 1;
                        continue;
                    }
                }

                other = true;
                index++;
            }

            foreach (int[] expression in found)
            {
                Add(content, node, parameter, scopes, sites, expression[0], expression[1], !other && found.Count == 1);
            }
        }

        private static void Add(string content, XnlNode node, XnlNodeParameter parameter, XnlScopes scopes,
            List<XnlBindingSite> sites, int open, int close, bool whole)
        {
            if (close <= open)
            {
                return;
            }

            sites.Add(new XnlBindingSite
            {
                Node = node,
                Parameter = parameter,
                Start = open + 1,
                Expression = content.Substring(open + 1, close - open - 1),
                TwoWay = content[open] == XnlExpressions.TWO_WAY_OPEN,
                Whole = whole,
                Scopes = scopes.Lines
            });
        }
    }
}
