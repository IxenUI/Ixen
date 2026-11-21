using System.Collections.Generic;

namespace Ixen.Core
{
    public sealed class FileFilter
    {
        public FileFilter(string name, params string[] extensions)
        {
            Name = name;
            Extensions = extensions ?? new string[0];
        }

        public string Name { get; }

        public IReadOnlyList<string> Extensions { get; }

        internal List<string> BareExtensions()
        {
            var bare = new List<string>();

            foreach (string extension in Extensions)
            {
                string one = (extension ?? string.Empty).Trim().TrimStart('*').TrimStart('.');

                if (one.Length > 0)
                {
                    bare.Add(one);
                }
            }

            return bare;
        }

        internal string Pattern()
        {
            List<string> bare = BareExtensions();

            return bare.Count == 0 ? "*.*" : "*." + string.Join(";*.", bare);
        }
    }
}
