using System;
using System.Collections.Generic;
using System.IO;

namespace Ixen.Core
{
    internal static class LocalFiles
    {
        internal static Stream OpenRead(string location)
            => new FileStream(location, FileMode.Open, FileAccess.Read, FileShare.Read);

        internal static Stream OpenWrite(string location)
            => new FileStream(location, FileMode.Create, FileAccess.Write, FileShare.None);

        internal static string NameOf(string location)
        {
            if (string.IsNullOrEmpty(location))
            {
                return string.Empty;
            }

            string trimmed = location.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);

            return string.IsNullOrEmpty(name) ? location : name;
        }

        internal static IReadOnlyList<FileEntry> List(string folder)
        {
            var entries = new List<FileEntry>();
            var directory = new DirectoryInfo(folder);

            foreach (DirectoryInfo child in directory.GetDirectories())
            {
                entries.Add(new FileEntry(child.FullName, child.Name, true, 0));
            }

            foreach (FileInfo child in directory.GetFiles())
            {
                entries.Add(new FileEntry(child.FullName, child.Name, false, child.Length));
            }

            entries.Sort(Compare);

            return entries;
        }

        internal static int Compare(FileEntry a, FileEntry b)
        {
            if (a.IsFolder != b.IsFolder)
            {
                return a.IsFolder ? -1 : 1;
            }

            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }
    }
}
