namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>Reads the expected generator output in Golden/. The files are copied to the test output directory by the project file.</summary>
internal static class GoldenFiles
{
    /// <summary>Line endings of a checkout and an editor's final newline must not decide whether a test passes.</summary>
    public static string Normalize(string text) => text.Replace("\r\n", "\n").TrimEnd('\n');

    public static string Read(string fileName) =>
        Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", fileName)));
}
