namespace Ixen.Core.Language.Xnl
{
    internal sealed class XnlCall
    {
        internal XnlCall(string name, int nameStart, int open, int argument)
        {
            Name = name;
            NameStart = nameStart;
            Open = open;
            Argument = argument;
        }

        internal string Name { get; }
        internal int NameStart { get; }
        internal int NameEnd => NameStart + Name.Length;
        internal int Open { get; }
        internal int Argument { get; }
    }
}
