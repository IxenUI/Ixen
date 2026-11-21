using System.Collections.Generic;
using System.Text;

namespace Ixen.Core
{
    public sealed class FilePickerOptions
    {
        public string Title { get; set; }

        public bool Multiple { get; set; }

        public IList<FileFilter> Filters { get; } = new List<FileFilter>();

        public string StartFolder { get; set; }

        public string SuggestedName { get; set; }

        internal IReadOnlyList<string> AllowedExtensions()
        {
            var allowed = new List<string>();

            foreach (FileFilter filter in Filters)
            {
                if (filter == null)
                {
                    continue;
                }

                List<string> bare = filter.BareExtensions();

                if (bare.Count == 0)
                {
                    return null;
                }

                foreach (string extension in bare)
                {
                    string lower = extension.ToLowerInvariant();

                    if (!allowed.Contains(lower))
                    {
                        allowed.Add(lower);
                    }
                }
            }

            return allowed.Count == 0 ? null : allowed;
        }

        internal string FilterText()
        {
            var text = new StringBuilder();

            foreach (FileFilter filter in Filters)
            {
                if (filter == null)
                {
                    continue;
                }

                if (text.Length > 0)
                {
                    text.Append('\n');
                }

                string pattern = filter.Pattern();
                string name = string.IsNullOrWhiteSpace(filter.Name) ? pattern : filter.Name.Replace('|', ' ').Replace('\n', ' ');

                text.Append(name).Append('|').Append(pattern);
            }

            return text.ToString();
        }
    }
}
