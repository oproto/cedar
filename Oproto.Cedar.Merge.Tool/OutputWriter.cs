using System.Text;

namespace Oproto.Cedar.Merge.Tool;

/// <summary>Writes output files: UTF-8 without BOM, LF, one trailing newline, parent directories created.</summary>
internal static class OutputWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>
    /// Writes all files or none: each file goes to a temporary name first and is moved into place after every
    /// temporary file was written, so an unwritable path leaves the existing files alone.
    /// </summary>
    /// <exception cref="ToolException">A file could not be written.</exception>
    public static void WriteAll(IReadOnlyList<KeyValuePair<string, string>> files)
    {
        var temporary = new List<KeyValuePair<string, string>>();
        try
        {
            foreach (var file in files)
            {
                var directory = Path.GetDirectoryName(file.Key);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var tempPath = file.Key + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tempPath, Utf8NoBom.GetBytes(Normalize(file.Value)));
                temporary.Add(new KeyValuePair<string, string>(tempPath, file.Key));
            }

            foreach (var pair in temporary)
            {
                File.Move(pair.Key, pair.Value, overwrite: true);
            }

            temporary.Clear();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot write the output file: {e.Message}", e);
        }
        finally
        {
            foreach (var pair in temporary)
            {
                try
                {
                    File.Delete(pair.Key);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Nothing more can be done for a leftover temporary file.
                }
            }
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n') + "\n";
}
