using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>The result of running the generator over one compilation.</summary>
internal sealed class GeneratorRun
{
    public GeneratorRun(
        ImmutableArray<Diagnostic> diagnostics,
        Compilation outputCompilation,
        GeneratorDriverRunResult result)
    {
        Diagnostics = diagnostics;
        OutputCompilation = outputCompilation;
        Result = result;

        var tree = result.GeneratedTrees.FirstOrDefault(t => t.FilePath.EndsWith("CedarFragment.g.cs", StringComparison.Ordinal));
        GeneratedSource = tree?.ToString();
        ActionNamesSource = result.GeneratedTrees
            .FirstOrDefault(t => t.FilePath.EndsWith("CedarActionNames.g.cs", StringComparison.Ordinal))
            ?.ToString();

        TypeNamesSource = result.GeneratedTrees
            .FirstOrDefault(t => t.FilePath.EndsWith("CedarTypeNames.g.cs", StringComparison.Ordinal))
            ?.ToString();
        // The consts are read through the symbols of the output compilation. That proves that the generated literals
        // compile and that the compiler reads back exactly the text the generator wrote.
        // The namespace of the generated classes belongs to the assembly, so the class is looked up by its name.
        var fragment = FindType(outputCompilation.Assembly.GlobalNamespace, "CedarFragment");
        GeneratedNamespace = fragment?.ContainingNamespace.ToDisplayString();
        Namespace = Const(fragment, "Namespace");
        SchemaJson = Const(fragment, "SchemaJson");
        ExternalsJson = Const(fragment, "ExternalsJson");
        PoliciesJson = Const(fragment, "PoliciesJson");
    }

    /// <summary>The diagnostics the generator reported (CEDAR001 to CEDAR012).</summary>
    public ImmutableArray<Diagnostic> Diagnostics { get; }

    public Compilation OutputCompilation { get; }

    public GeneratorDriverRunResult Result { get; }

    /// <summary>The text of CedarFragment.g.cs, or null when the generator did not emit it.</summary>
    public string? GeneratedSource { get; }

    /// <summary>The text of CedarActionNames.g.cs, or null when the generator did not emit it.</summary>
    public string? ActionNamesSource { get; }

    /// <summary>The text of CedarTypeNames.g.cs, or null when the generator did not emit it.</summary>
    public string? TypeNamesSource { get; }
    /// <summary>The C# namespace of the generated classes, or null when the generator did not emit CedarFragment.</summary>
    public string? GeneratedNamespace { get; }

    /// <summary>
    /// A generated type of the output compilation by its name below the generated namespace: <c>CedarTypeNames+Entities</c>.
    /// </summary>
    public INamedTypeSymbol? GeneratedType(string nameInNamespace) =>
        GeneratedNamespace is null ? null : OutputCompilation.GetTypeByMetadataName(GeneratedNamespace + "." + nameInNamespace);

    public string? Namespace { get; }

    public string? SchemaJson { get; }

    public string? ExternalsJson { get; }

    /// <summary>The <c>PoliciesJson</c> constant of CedarFragment, or null when the generator did not write it.</summary>
    public string? PoliciesJson { get; }

    public bool HasFragment => GeneratedSource is not null;

    /// <summary>The exception that made the generator fail, or null. A failing generator is reported by the compiler as CS8785.</summary>
    public Exception? GeneratorException => Result.Results.Select(r => r.Exception).FirstOrDefault(e => e is not null);

    public IReadOnlyList<string> DiagnosticIds => Diagnostics.Select(d => d.Id).ToList();

    /// <summary>The compiler errors of the output compilation, which includes the generated source.</summary>
    public IReadOnlyList<Diagnostic> CompilationErrors =>
        OutputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    /// <summary>The compiler errors that are located in a generated file. They mean the generator wrote code that does not compile.</summary>
    public IReadOnlyList<Diagnostic> GeneratedCodeErrors
    {
        get
        {
            var generated = new HashSet<SyntaxTree>(Result.GeneratedTrees);
            return CompilationErrors.Where(d => d.Location.SourceTree is { } tree && generated.Contains(tree)).ToList();
        }
    }

    private static INamedTypeSymbol? FindType(INamespaceSymbol container, string name)
    {
        foreach (var type in container.GetTypeMembers(name))
        {
            return type;
        }

        foreach (var child in container.GetNamespaceMembers())
        {
            if (FindType(child, name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static string? Const(INamedTypeSymbol? type, string name) =>
        type?.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault()?.ConstantValue as string;
}

internal static class GeneratorHarness
{
    private static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(CreateReferences);

    public static CSharpParseOptions DefaultParseOptions { get; } = new(LanguageVersion.CSharp12);

    public static CSharpCompilation CreateCompilation(
        string source,
        string assemblyName = "GeneratorInput",
        CSharpParseOptions? parseOptions = null,
        IEnumerable<MetadataReference>? extraReferences = null,
        bool nullable = true) =>
        CreateCompilation(new[] { source }, assemblyName, parseOptions, extraReferences, nullable);

    /// <summary>One syntax tree per source. The file names are File0.cs, File1.cs and so on.</summary>
    public static CSharpCompilation CreateCompilation(
        IEnumerable<string> sources,
        string assemblyName = "GeneratorInput",
        CSharpParseOptions? parseOptions = null,
        IEnumerable<MetadataReference>? extraReferences = null,
        bool nullable = true) =>
        CreateCompilation(
            sources.Select((text, index) => ("File" + index + ".cs", text)),
            assemblyName,
            parseOptions,
            extraReferences,
            nullable);

    /// <summary>One syntax tree per file, in the given order. Use it when the file path matters.</summary>
    public static CSharpCompilation CreateCompilation(
        IEnumerable<(string Path, string Text)> files,
        string assemblyName = "GeneratorInput",
        CSharpParseOptions? parseOptions = null,
        IEnumerable<MetadataReference>? extraReferences = null,
        bool nullable = true)
    {
        var options = parseOptions ?? DefaultParseOptions;
        var trees = files.Select(file => CSharpSyntaxTree.ParseText(file.Text, options, path: file.Path));
        return CSharpCompilation.Create(
            assemblyName,
            trees,
            References.Value.Concat(extraReferences ?? Enumerable.Empty<MetadataReference>()),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: nullable ? NullableContextOptions.Enable : NullableContextOptions.Disable));
    }

    public static GeneratorRun Run(string source, IEnumerable<MetadataReference>? extraReferences = null) =>
        Run(CreateCompilation(source, extraReferences: extraReferences));

    public static GeneratorRun Run(IEnumerable<string> sources) => Run(CreateCompilation(sources));

    /// <summary>Runs the generator with MSBuild properties, as the build passes them (<c>CedarGeneratedNamespace</c>).</summary>
    public static GeneratorRun Run(string source, IReadOnlyDictionary<string, string> buildProperties) =>
        Run(CreateCompilation(source), buildProperties);

    public static GeneratorRun Run(CSharpCompilation compilation, IReadOnlyDictionary<string, string>? buildProperties = null)
    {
        var driver = CreateDriver(compilation.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions, trackSteps: false, buildProperties);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);
        var run = new GeneratorRun(diagnostics, outputCompilation, driver.GetRunResult());

        // Whatever a test asserts, a generator that writes code that does not compile is always a failure.
        if (run.GeneratedCodeErrors.Count > 0)
        {
            throw new InvalidOperationException(
                "The generated source does not compile:\n" + string.Join("\n", run.GeneratedCodeErrors.Select(e => e.ToString())));
        }

        return run;
    }

    /// <summary>
    /// Emits a compilation to an in-memory assembly and references the image, the way a build references a library. A symbol
    /// of that reference comes from metadata, with no source position, unlike one of <c>ToMetadataReference()</c>.
    /// </summary>
    public static MetadataReference EmitReference(CSharpCompilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
        {
            throw new InvalidOperationException("The library does not compile:\n" + string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        }

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    public static GeneratorDriver CreateDriver(
        CSharpParseOptions? parseOptions = null,
        bool trackSteps = false,
        IReadOnlyDictionary<string, string>? buildProperties = null) =>
        CSharpGeneratorDriver.Create(
            generators: new[] { new CedarSourceGenerator().AsSourceGenerator() },
            additionalTexts: null,
            parseOptions: parseOptions ?? DefaultParseOptions,
            optionsProvider: buildProperties is null ? null : new BuildPropertiesProvider(buildProperties),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: trackSteps));

    private static IReadOnlyList<MetadataReference> CreateReferences()
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToList();

        // The test sources use the Cedar attributes, so Oproto.Cedar.dll must be referenced. It is normally on the
        // trusted platform list already; adding it by path keeps that independent of how the test host is started.
        trusted.Add(typeof(CedarEntityAttribute).Assembly.Location);
        return trusted
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
    }
}

/// <summary>The analyzer config options that the build writes for the compiler visible MSBuild properties: <c>build_property.Name</c>.</summary>
internal sealed class BuildPropertiesProvider : AnalyzerConfigOptionsProvider
{
    private readonly Options _global;

    public BuildPropertiesProvider(IReadOnlyDictionary<string, string> buildProperties)
    {
        _global = new Options(buildProperties.ToDictionary(pair => "build_property." + pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase));
    }

    public override AnalyzerConfigOptions GlobalOptions => _global;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Options.Empty;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => Options.Empty;

    private sealed class Options : AnalyzerConfigOptions
    {
        public static readonly Options Empty = new(new Dictionary<string, string>());

        private readonly IReadOnlyDictionary<string, string> _values;

        public Options(IReadOnlyDictionary<string, string> values) => _values = values;

        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
        {
            var found = _values.TryGetValue(key, out var text);
            value = text;
            return found;
        }
    }
}
