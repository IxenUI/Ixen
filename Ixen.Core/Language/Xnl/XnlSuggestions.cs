using System;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlSuggestions
    {
        private const int MAXIMUM = 3;

        internal static IReadOnlyList<string> Closest(string word, IEnumerable<string> candidates)
        {
            if (string.IsNullOrEmpty(word) || candidates == null)
            {
                return new string[0];
            }

            int allowed = Math.Max(1, word.Length / 3);
            string lowered = word.ToLowerInvariant();

            return candidates
                .Where(c => !string.IsNullOrEmpty(c) && !string.Equals(c, word, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Select(c => new { Name = c, Distance = Distance(lowered, c.ToLowerInvariant()) })
                .Where(c => c.Distance <= allowed)
                .OrderBy(c => c.Distance)
                .ThenBy(c => c.Name, StringComparer.Ordinal)
                .Take(MAXIMUM)
                .Select(c => c.Name)
                .ToArray();
        }

        internal static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];

            for (int i = 0; i <= a.Length; i++)
            {
                d[i, 0] = i;
            }

            for (int j = 0; j <= b.Length; j++)
            {
                d[0, j] = j;
            }

            for (int i = 1; i <= a.Length; i++)
            {
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int best = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);

                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    {
                        best = Math.Min(best, d[i - 2, j - 2] + 1);
                    }

                    d[i, j] = best;
                }
            }

            return d[a.Length, b.Length];
        }
    }
}
