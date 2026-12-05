using Ixen.Core.Rendering;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;

namespace Ixen.Core.Visual
{
    public static class Fonts
    {
        private const int NORMAL = 400;
        private const int MEDIUM = 500;

        private static readonly object _lock = new object();

        private static readonly Dictionary<string, List<SKTypeface>> _families =
            new Dictionary<string, List<SKTypeface>>(StringComparer.OrdinalIgnoreCase);

        public static string Register(byte[] data, string family = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            SKTypeface face;

            using (SKData copy = SKData.CreateCopy(data))
            {
                face = SKTypeface.FromData(copy);
            }

            return Add(face, family);
        }

        public static string Register(Stream stream, string family = null)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            using (MemoryStream memory = new MemoryStream())
            {
                stream.CopyTo(memory);

                return Register(memory.ToArray(), family);
            }
        }

        public static string RegisterFile(string path, string family = null)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            return Register(File.ReadAllBytes(path), family);
        }

        public static bool IsRegistered(string family)
        {
            if (string.IsNullOrWhiteSpace(family))
            {
                return false;
            }

            lock (_lock)
            {
                return _families.ContainsKey(family.Trim());
            }
        }

        private static string Add(SKTypeface face, string family)
        {
            if (face == null)
            {
                throw new ArgumentException("The data is not a font Skia can read.");
            }

            string name = string.IsNullOrWhiteSpace(family) ? face.FamilyName : family.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                face.Dispose();

                throw new ArgumentException("The font names no family; pass one.");
            }

            lock (_lock)
            {
                if (!_families.TryGetValue(name, out List<SKTypeface> faces))
                {
                    faces = new List<SKTypeface>();
                    _families[name] = faces;
                }

                faces.Add(face);
                FontCache.Clear();
            }

            return name;
        }

        internal static SKTypeface Find(string family, int weight, bool italic)
        {
            if (string.IsNullOrWhiteSpace(family))
            {
                return null;
            }

            lock (_lock)
            {
                if (_families.Count == 0 || !_families.TryGetValue(family.Trim(), out List<SKTypeface> faces))
                {
                    return null;
                }

                SKTypeface best = null;

                foreach (SKTypeface face in faces)
                {
                    if (best == null || Better(face, best, weight, italic))
                    {
                        best = face;
                    }
                }

                return best;
            }
        }

        private static bool Better(SKTypeface face, SKTypeface than, int weight, bool italic)
        {
            bool faceSlant = IsItalic(face) == italic;
            bool thanSlant = IsItalic(than) == italic;

            if (faceSlant != thanSlant)
            {
                return faceSlant;
            }

            return Rank(face.FontWeight, weight) < Rank(than.FontWeight, weight);
        }

        private static bool IsItalic(SKTypeface face) => face.FontSlant != SKFontStyleSlant.Upright;

        private static int Rank(int available, int wanted)
        {
            if (available == wanted)
            {
                return 0;
            }

            if (wanted == NORMAL && available == MEDIUM)
            {
                return 1;
            }

            if (wanted == MEDIUM && available == NORMAL)
            {
                return 1;
            }

            bool lighterFirst = wanted <= MEDIUM;
            bool lighter = available < wanted;
            int distance = Math.Abs(available - wanted);

            return lighter == lighterFirst ? 2 + distance : 2000 + distance;
        }
    }
}
