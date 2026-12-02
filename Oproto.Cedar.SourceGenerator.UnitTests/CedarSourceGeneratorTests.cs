using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Oproto.Cedar.SourceGenerator;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

public class CedarSourceGeneratorTests
{
    [Fact]
    public void PlaceholderGeneratorEmitsNothing()
    {
        var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);
        var references = trustedAssemblies.Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "GeneratorInput",
            new[] { CSharpSyntaxTree.ParseText("public class Sample { }") },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new CedarSourceGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);

        diagnostics.Should().BeEmpty();
        driver.GetRunResult().GeneratedTrees.Should().BeEmpty();
        outputCompilation.SyntaxTrees.Should().HaveCount(1);
    }
}
