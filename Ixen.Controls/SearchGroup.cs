using System.Collections.Generic;

namespace Ixen.Controls
{
    public sealed class SearchGroup
    {
        public SearchGroup(string title, IEnumerable<string> suggestions)
        {
            Title = title;
            Suggestions = suggestions == null ? new List<string>() : new List<string>(suggestions);
        }

        public string Title { get; }

        public IReadOnlyList<string> Suggestions { get; }
    }
}
