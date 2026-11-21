namespace Ixen.Core
{
    public sealed class FileEntry
    {
        public FileEntry(string location, string name, bool isFolder, long length)
        {
            Location = location;
            Name = name;
            IsFolder = isFolder;
            Length = length;
        }

        public string Location { get; }

        public string Name { get; }

        public bool IsFolder { get; }

        public long Length { get; }

        public override string ToString() => Name;
    }
}
