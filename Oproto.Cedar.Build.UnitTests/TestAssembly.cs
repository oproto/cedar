using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
namespace Oproto.Cedar.Build.UnitTests;
/// <summary>Compiles C# text to a temporary dll and cleans up with the temporary directory.</summary>
internal sealed class TestDirectory : IDisposable
{
    public TestDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cedar-build-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }
    public string Path { get; }
    public string Combine(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
internal static class TestAssembly
{
    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var trusted = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return trusted
            .Append(typeof(CedarEntityAttribute).Assembly.Location)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    });
    /// <summary>Compiles the source and returns the path of the dll.</summary>
    public static string Compile(TestDirectory directory, string source, string name = "Subject")
    {
        var compilation = CSharpCompilation.Create(
            name,
            new[] { CSharpSyntaxTree.ParseText(source) },
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var path = directory.Combine(name + ".dll");
        var result = compilation.Emit(path);
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        }
        return path;
    }
    /// <summary>
    /// The source of a <c>CedarFragment</c> class like the one the generator emits, in the namespace <paramref name="generatedNamespace"/>
    /// (<c>Subject.Cedar.Generated</c>, the default of the assembly <c>Subject</c>, when it is not given).
    /// </summary>
    public static string FragmentSource(
        string? @namespace,
        string? schemaJson,
        string? externalsJson,
        string? policiesJson = null,
        string generatedNamespace = "Subject.Cedar.Generated") =>
        "namespace " + generatedNamespace + " { internal static class CedarFragment {"
        + Member("Namespace", @namespace)
        + Member("SchemaJson", schemaJson)
        + Member("ExternalsJson", externalsJson)
        + Member("PoliciesJson", policiesJson)
        + " } }";
    private static string Member(string name, string? value) =>
        value is null ? string.Empty : $" public const string {name} = {SymbolDisplay.FormatLiteral(value, quote: true)};";
}
