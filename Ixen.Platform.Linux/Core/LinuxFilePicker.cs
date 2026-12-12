using Ixen.Core;
using Ixen.Platform.Linux.NativeApi;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Ixen.Platform.Linux
{
    internal sealed class LinuxFilePicker : IFilePicker
    {
        private static readonly IReadOnlyList<string> NONE = new string[0];
        private static readonly char[] SEPARATOR = { '\n' };

        private readonly Func<IntPtr> _window;

        internal LinuxFilePicker(Func<IntPtr> window)
        {
            _window = window;
        }

        public async Task<IReadOnlyList<string>> OpenAsync(FilePickerOptions options)
        {
            string paths = await Pick(options?.Multiple == true ? LinuxPickKind.Files : LinuxPickKind.File, options)
                .ConfigureAwait(true);

            return paths == null ? NONE : paths.Split(SEPARATOR, StringSplitOptions.RemoveEmptyEntries);
        }

        public Task<string> OpenFolderAsync(FilePickerOptions options) => Pick(LinuxPickKind.Folder, options);

        public Task<string> SaveAsync(FilePickerOptions options) => Pick(LinuxPickKind.Save, options);

        public Stream OpenRead(string location) => LocalFiles.OpenRead(location);

        public Stream OpenWrite(string location) => LocalFiles.OpenWrite(location);

        public string NameOf(string location) => LocalFiles.NameOf(location);

        public IReadOnlyList<FileEntry> List(string folder) => LocalFiles.List(folder);

        private Task<string> Pick(LinuxPickKind kind, FilePickerOptions options)
        {
            options = options ?? new FilePickerOptions();

            var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            IntPtr window = _window();
            string filters = options.FilterText();

            var thread = new Thread(() =>
            {
                try
                {
                    int outcome = LinuxApi.PickFiles(window, (int)kind, options.Title, filters, options.StartFolder,
                        options.SuggestedName, out IntPtr result);

                    string text = null;

                    if (result != IntPtr.Zero)
                    {
                        text = Marshal.PtrToStringUTF8(result);
                        LinuxApi.FreePicked(result);
                    }

                    if (outcome < 0)
                    {
                        answer.SetException(new InvalidOperationException(
                            "No file dialog answered: the desktop has no xdg-desktop-portal with a FileChooser."));
                        return;
                    }

                    answer.SetResult(outcome == 1 ? text : null);
                }
                catch (Exception error)
                {
                    answer.TrySetException(error);
                }
            })
            {
                IsBackground = true,
                Name = "Ixen file dialog"
            };

            thread.Start();

            return answer.Task;
        }
    }
}
