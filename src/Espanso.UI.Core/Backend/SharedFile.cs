using System.Text;

namespace Espanso.UI.Core.Backend;

/// <summary>Reads files that other programs can be writing, like espanso or a text editor.</summary>
internal static class SharedFile
{
    public static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public static string ReadAllText(string path)
    {
        using var reader = new StreamReader(Open(path), Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
