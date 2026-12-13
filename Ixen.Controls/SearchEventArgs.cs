using System;

namespace Ixen.Controls
{
    public class SearchEventArgs : EventArgs
    {
        public SearchEventArgs(string text, int index)
            : this(text, index, null)
        {
        }

        public SearchEventArgs(string text, int index, string group)
        {
            Text = text;
            Index = index;
            Group = group;
        }

        public string Text { get; }

        public int Index { get; }

        public string Group { get; }
    }
}
