using Android.Content;
using Android.Database;
using Android.Provider;
using Android.Webkit;
using Ixen.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AndroidUri = Android.Net.Uri;

namespace Ixen.View.Android
{
    internal sealed class AndroidFilePicker : IFilePicker
    {
        private const string CONTENT = "content://";
        private const string EVERYTHING = "*/*";
        private const string BYTES = "application/octet-stream";

        private static readonly IReadOnlyList<string> NONE = new string[0];

        private readonly Context _context;

        internal AndroidFilePicker(Context context)
        {
            _context = context;
        }

        private ContentResolver Resolver => _context.ContentResolver;

        public async Task<IReadOnlyList<string>> OpenAsync(FilePickerOptions options)
        {
            options = options ?? new FilePickerOptions();

            var pick = new Intent(Intent.ActionOpenDocument);

            pick.AddCategory(Intent.CategoryOpenable);
            pick.PutExtra(Intent.ExtraAllowMultiple, options.Multiple);
            Restrict(pick, options.AllowedExtensions());
            StartIn(pick, options.StartFolder);

            Intent data = await PickerActivity.Start(_context, pick).ConfigureAwait(true);

            if (data == null)
            {
                return NONE;
            }

            var picked = new List<string>();

            if (data.ClipData != null)
            {
                for (int i = 0; i < data.ClipData.ItemCount; i++)
                {
                    Add(picked, data.ClipData.GetItemAt(i)?.Uri, data.Flags);
                }
            }

            if (picked.Count == 0)
            {
                Add(picked, data.Data, data.Flags);
            }

            return picked;
        }

        public async Task<string> OpenFolderAsync(FilePickerOptions options)
        {
            var pick = new Intent(Intent.ActionOpenDocumentTree);

            StartIn(pick, options?.StartFolder);

            Intent data = await PickerActivity.Start(_context, pick).ConfigureAwait(true);
            AndroidUri tree = data?.Data;

            if (tree == null)
            {
                return null;
            }

            Keep(tree, data.Flags);

            return tree.ToString();
        }

        public async Task<string> SaveAsync(FilePickerOptions options)
        {
            options = options ?? new FilePickerOptions();

            var pick = new Intent(Intent.ActionCreateDocument);
            IReadOnlyList<string> allowed = options.AllowedExtensions();
            string extension = Path.GetExtension(options.SuggestedName ?? string.Empty).TrimStart('.');

            if (extension.Length == 0 && allowed != null)
            {
                extension = allowed[0];
            }

            pick.AddCategory(Intent.CategoryOpenable);
            pick.SetType(MimeOf(extension) ?? BYTES);

            if (!string.IsNullOrEmpty(options.SuggestedName))
            {
                pick.PutExtra(Intent.ExtraTitle, options.SuggestedName);
            }

            StartIn(pick, options.StartFolder);

            Intent data = await PickerActivity.Start(_context, pick).ConfigureAwait(true);
            AndroidUri document = data?.Data;

            if (document == null)
            {
                return null;
            }

            Keep(document, data.Flags);

            return document.ToString();
        }

        public Stream OpenRead(string location)
        {
            if (!IsContent(location))
            {
                return LocalFiles.OpenRead(location);
            }

            return Resolver.OpenInputStream(AndroidUri.Parse(location))
                ?? throw new FileNotFoundException("nothing answers at " + location, location);
        }

        public Stream OpenWrite(string location)
        {
            if (!IsContent(location))
            {
                return LocalFiles.OpenWrite(location);
            }

            return Resolver.OpenOutputStream(AndroidUri.Parse(location), "wt")
                ?? throw new FileNotFoundException("nothing answers at " + location, location);
        }

        public string NameOf(string location)
        {
            if (!IsContent(location))
            {
                return LocalFiles.NameOf(location);
            }

            AndroidUri uri = AndroidUri.Parse(location);

            if (IsTreeRoot(uri))
            {
                uri = DocumentsContract.BuildDocumentUriUsingTree(uri, DocumentsContract.GetTreeDocumentId(uri));
            }

            using (ICursor cursor = Resolver.Query(uri, new[] { IOpenableColumns.DisplayName }, null, null, null))
            {
                if (cursor != null && cursor.MoveToFirst() && !cursor.IsNull(0))
                {
                    return cursor.GetString(0);
                }
            }

            return uri.LastPathSegment ?? location;
        }

        public IReadOnlyList<FileEntry> List(string folder)
        {
            if (!IsContent(folder))
            {
                return LocalFiles.List(folder);
            }

            AndroidUri tree = AndroidUri.Parse(folder);
            string parent = IsTreeRoot(tree) ? DocumentsContract.GetTreeDocumentId(tree) : DocumentsContract.GetDocumentId(tree);
            AndroidUri children = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, parent);
            string[] columns =
            {
                DocumentsContract.Document.ColumnDocumentId,
                DocumentsContract.Document.ColumnDisplayName,
                DocumentsContract.Document.ColumnMimeType,
                DocumentsContract.Document.ColumnSize
            };
            var entries = new List<FileEntry>();

            using (ICursor cursor = Resolver.Query(children, columns, null, null, null))
            {
                while (cursor != null && cursor.MoveToNext())
                {
                    string id = cursor.GetString(0);
                    bool isFolder = cursor.GetString(2) == DocumentsContract.Document.MimeTypeDir;
                    long length = isFolder || cursor.IsNull(3) ? 0 : cursor.GetLong(3);
                    string location = DocumentsContract.BuildDocumentUriUsingTree(tree, id).ToString();

                    entries.Add(new FileEntry(location, cursor.GetString(1) ?? id, isFolder, length));
                }
            }

            entries.Sort(LocalFiles.Compare);

            return entries;
        }

        private static bool IsContent(string location)
            => location != null && location.StartsWith(CONTENT, StringComparison.OrdinalIgnoreCase);

        private static bool IsTreeRoot(AndroidUri uri)
        {
            IList<string> segments = uri.PathSegments;

            return segments != null && segments.Count == 2 && segments[0] == "tree";
        }

        private static string MimeOf(string extension)
            => string.IsNullOrEmpty(extension) ? null : MimeTypeMap.Singleton?.GetMimeTypeFromExtension(extension.ToLowerInvariant());

        private static void Restrict(Intent pick, IReadOnlyList<string> allowed)
        {
            var types = new List<string>();

            if (allowed != null)
            {
                foreach (string extension in allowed)
                {
                    string mime = MimeOf(extension);

                    if (mime == null)
                    {
                        types.Clear();
                        break;
                    }

                    if (!types.Contains(mime))
                    {
                        types.Add(mime);
                    }
                }
            }

            if (types.Count == 1)
            {
                pick.SetType(types[0]);
                return;
            }

            pick.SetType(EVERYTHING);

            if (types.Count > 1)
            {
                pick.PutExtra(Intent.ExtraMimeTypes, types.ToArray());
            }
        }

        private static void StartIn(Intent pick, string folder)
        {
            if (IsContent(folder) && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                pick.PutExtra(DocumentsContract.ExtraInitialUri, AndroidUri.Parse(folder));
            }
        }

        private void Add(List<string> picked, AndroidUri uri, ActivityFlags granted)
        {
            if (uri == null)
            {
                return;
            }

            Keep(uri, granted);
            picked.Add(uri.ToString());
        }

        private void Keep(AndroidUri uri, ActivityFlags granted)
        {
            ActivityFlags wanted = granted & (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);

            if (wanted == 0)
            {
                wanted = ActivityFlags.GrantReadUriPermission;
            }

            try
            {
                Resolver.TakePersistableUriPermission(uri, wanted);
            }
            catch (Java.Lang.SecurityException)
            {
            }
        }
    }
}
