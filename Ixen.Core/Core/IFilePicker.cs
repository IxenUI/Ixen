using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Ixen.Core
{
    public interface IFilePicker
    {
        Task<IReadOnlyList<string>> OpenAsync(FilePickerOptions options);

        Task<string> OpenFolderAsync(FilePickerOptions options);

        Task<string> SaveAsync(FilePickerOptions options);

        Stream OpenRead(string location);

        Stream OpenWrite(string location);

        string NameOf(string location);

        IReadOnlyList<FileEntry> List(string folder);
    }
}
