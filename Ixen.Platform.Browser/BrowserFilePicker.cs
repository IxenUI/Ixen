using Ixen.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace Ixen.Platform.Browser
{
    internal sealed class BrowserFilePicker : IFilePicker
    {
        private const string SCHEME = "browser-file:";

        private static readonly IReadOnlyList<string> NOTHING = new string[0];
        private static readonly IReadOnlyList<FileEntry> NO_ENTRIES = new FileEntry[0];

        private readonly Dictionary<int, string> _names = new();

        public async Task<IReadOnlyList<string>> OpenAsync(FilePickerOptions options)
        {
            options ??= new FilePickerOptions();

            string answer = await BrowserInterop.PickFiles(Accept(options), options.Multiple);
            IReadOnlyList<string> picked = Adopt(this, answer);

            return picked.Count == 0 ? NOTHING : picked;
        }

        internal static IReadOnlyList<string> Adopt(BrowserFilePicker picker, string answer)
        {
            var adopted = new List<string>();

            using (JsonDocument document = JsonDocument.Parse(string.IsNullOrEmpty(answer) ? "[]" : answer))
            {
                foreach (JsonElement file in document.RootElement.EnumerateArray())
                {
                    int id = file[0].GetInt32();

                    if (picker != null)
                    {
                        picker._names[id] = file[1].GetString();
                    }

                    adopted.Add(LocationOf(id));
                }
            }

            return adopted;
        }

        public Task<string> OpenFolderAsync(FilePickerOptions options) => Task.FromResult<string>(null);

        public async Task<string> SaveAsync(FilePickerOptions options)
        {
            options ??= new FilePickerOptions();

            string name = string.IsNullOrWhiteSpace(options.SuggestedName) ? "untitled" : options.SuggestedName;
            string answer = await BrowserInterop.PickSave(name, Accept(options));

            if (string.IsNullOrEmpty(answer))
            {
                return null;
            }

            using (JsonDocument document = JsonDocument.Parse(answer))
            {
                int id = document.RootElement[0].GetInt32();

                _names[id] = document.RootElement[1].GetString();

                return LocationOf(id);
            }
        }

        public Stream OpenRead(string location)
        {
            int id = IdOf(location);
            int size = BrowserInterop.FileSize(id);

            if (size < 0)
            {
                throw new FileNotFoundException("The browser holds no file at this location.", location);
            }

            var bytes = new byte[size];

            BrowserInterop.FileRead(id, bytes);

            return new MemoryStream(bytes, false);
        }

        public Stream OpenWrite(string location) => new SavingStream(IdOf(location));

        public string NameOf(string location)
            => _names.TryGetValue(IdOf(location), out string name) ? name : null;

        public IReadOnlyList<FileEntry> List(string folder) => NO_ENTRIES;

        private static string LocationOf(int id) => SCHEME + id.ToString(CultureInfo.InvariantCulture);

        private static int IdOf(string location)
        {
            if (location != null && location.StartsWith(SCHEME, StringComparison.Ordinal)
                && int.TryParse(location.Substring(SCHEME.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                return id;
            }

            throw new ArgumentException("Not a location this browser picker gave.", nameof(location));
        }

        internal static string Accept(FilePickerOptions options)
        {
            IReadOnlyList<string> allowed = options.AllowedExtensions();

            if (allowed == null)
            {
                return string.Empty;
            }

            var accept = new List<string>();

            foreach (string extension in allowed)
            {
                accept.Add("." + extension);
            }

            return string.Join(",", accept);
        }

        private sealed class SavingStream : MemoryStream
        {
            private readonly int _id;
            private bool _saved;

            internal SavingStream(int id)
            {
                _id = id;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && !_saved)
                {
                    _saved = true;
                    BrowserInterop.FileWrite(_id, new Span<byte>(GetBuffer(), 0, (int)Length));
                }

                base.Dispose(disposing);
            }
        }
    }
}
