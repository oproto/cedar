using System.Text;
namespace Oproto.Cedar.Build.UnitTests;
public class WriteCedarFragmentTaskTests : IDisposable
{
    private const string SchemaFile = "Subject.cedarschema.json";
    private const string ExternalsFile = "Subject.cedarexternals.json";
    private const string PoliciesFile = "Subject.cedarpolicies.json";
    private readonly TestDirectory _directory = new();
    private readonly FakeBuildEngine _engine = new();
    public void Dispose() => _directory.Dispose();
    private string OutputDirectory => _directory.Combine("out", "cedar");
    private WriteCedarFragmentTask CreateTask(string assemblyPath) => new()
    {
        BuildEngine = _engine,
        AssemblyPath = assemblyPath,
        AssemblyName = "Subject",
        OutputDirectory = OutputDirectory,
    };
    private string Compile(string source) => TestAssembly.Compile(_directory, source);
    private string CompileFragment(string? schema = "{\"Billing\":{}}", string? externals = "{\"externalTypes\":[]}") =>
        Compile(TestAssembly.FragmentSource("Billing", schema, externals));
    private void WriteStaleFiles()
    {
        Directory.CreateDirectory(OutputDirectory);
        File.WriteAllText(Path.Combine(OutputDirectory, SchemaFile), "stale");
        File.WriteAllText(Path.Combine(OutputDirectory, ExternalsFile), "stale");
        File.WriteAllText(Path.Combine(OutputDirectory, PoliciesFile), "stale");
    }
    private string[] FilesInOutputDirectory() =>
        Directory.Exists(OutputDirectory) ? Directory.GetFiles(OutputDirectory) : Array.Empty<string>();
    [Fact]
    public void WritesBothFilesWithTrailingNewlineAndNoBom()
    {
        var task = CreateTask(CompileFragment("{\"a\":1}", "{\"b\":2}"));
        task.Execute().Should().BeTrue();
        var schemaBytes = File.ReadAllBytes(Path.Combine(OutputDirectory, SchemaFile));
        var externalsBytes = File.ReadAllBytes(Path.Combine(OutputDirectory, ExternalsFile));
        Encoding.UTF8.GetString(schemaBytes).Should().Be("{\"a\":1}\n");
        Encoding.UTF8.GetString(externalsBytes).Should().Be("{\"b\":2}\n");
        schemaBytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        externalsBytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        _engine.Errors.Should().BeEmpty();
        _engine.Warnings.Should().BeEmpty();
    }
    [Fact]
    public void CreatesAMissingOutputDirectory_AndReportsTheWrittenFiles()
    {
        Directory.Exists(OutputDirectory).Should().BeFalse();
        var task = CreateTask(CompileFragment());
        task.Execute().Should().BeTrue();
        task.WrittenFiles.Select(item => item.ItemSpec).Should().Equal(
            Path.Combine(OutputDirectory, SchemaFile),
            Path.Combine(OutputDirectory, ExternalsFile));
        task.WrittenFiles.Select(item => item.ItemSpec).Should().OnlyContain(path => File.Exists(path));
    }
    [Fact]
    public void LargeValuesWithQuotesNewlinesNonAsciiAndSurrogatePairsRoundTrip()
    {
        const string unit = "\"quoted\" line\n\u00e9\u4e2d\U0001F600 \\ end ";
        var schema = string.Concat(Enumerable.Repeat(unit, 200 * 1024 / unit.Length + 1));
        var externals = "\U0001F600" + schema;
        schema.Length.Should().BeGreaterThan(200 * 1024);
        var task = CreateTask(Compile(TestAssembly.FragmentSource("Billing", schema, externals)));
        task.Execute().Should().BeTrue();
        File.ReadAllText(Path.Combine(OutputDirectory, SchemaFile), new UTF8Encoding(false)).Should().Be(schema + "\n");
        File.ReadAllText(Path.Combine(OutputDirectory, ExternalsFile), new UTF8Encoding(false)).Should().Be(externals + "\n");
    }
    [Fact]
    public void AssemblyWithoutFragmentAndWithoutCedarTypes_IsAQuietNoOp()
    {
        var task = CreateTask(Compile("public class Plain { }"));
        task.Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().BeEmpty();
        Directory.Exists(OutputDirectory).Should().BeFalse();
        task.WrittenFiles.Should().BeEmpty();
        _engine.Errors.Should().BeEmpty();
        _engine.Warnings.Should().BeEmpty();
    }
    [Fact]
    public void AssemblyWithoutFragmentAndWithoutCedarTypes_RemovesStaleFiles()
    {
        WriteStaleFiles();
        CreateTask(Compile("public class Plain { }")).Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().BeEmpty();
    }
    [Theory]
    [InlineData("[Oproto.Cedar.CedarEntity] public class Invoice { }")]
    [InlineData("[Oproto.Cedar.CedarRecord] public class Address { }")]
    [InlineData("[Oproto.Cedar.CedarExternal(\"Identity::Tenant\")] public sealed class TenantRef { }")]
    [InlineData("[Oproto.Cedar.CedarActions] public static class Acts { }")]
    [InlineData("public static class Pols { [Oproto.Cedar.CedarPolicy] public const string P = \"permit (principal, action, resource);\"; }")]
    public void CedarTypesWithoutFragment_FailWithAGeneratorErrorAndRemoveStaleFiles(string source)
    {
        WriteStaleFiles();
        var task = CreateTask(Compile(source));
        task.Execute().Should().BeFalse();
        _engine.Errors.Should().ContainSingle().Which.Message.Should().StartWith("Oproto.Cedar:").And.Contain("source generator");
        FilesInOutputDirectory().Should().BeEmpty();
        task.WrittenFiles.Should().BeEmpty();
    }
    [Fact]
    public void WritesThePoliciesFileWithTrailingNewlineAndNoBom_AndReportsItLast()
    {
        var task = CreateTask(Compile(TestAssembly.FragmentSource("Billing", "{\"a\":1}", "{\"b\":2}", "{\"c\":3}")));
        task.Execute().Should().BeTrue();
        var bytes = File.ReadAllBytes(Path.Combine(OutputDirectory, PoliciesFile));
        Encoding.UTF8.GetString(bytes).Should().Be("{\"c\":3}\n");
        bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        task.WrittenFiles.Select(item => item.ItemSpec).Should().Equal(
            Path.Combine(OutputDirectory, SchemaFile),
            Path.Combine(OutputDirectory, ExternalsFile),
            Path.Combine(OutputDirectory, PoliciesFile));
        _engine.Errors.Should().BeEmpty();
        _engine.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void WithoutAPoliciesConst_WritesTwoFilesAndRemovesAStalePoliciesFile()
    {
        WriteStaleFiles();
        var task = CreateTask(CompileFragment());
        task.Execute().Should().BeTrue();
        FilesInOutputDirectory().Select(Path.GetFileName).Should().BeEquivalentTo(SchemaFile, ExternalsFile);
        task.WrittenFiles.Should().HaveCount(2);
    }

    [Fact]
    public void AnEmptyPoliciesConst_IsOneErrorAndLeavesNoFiles()
    {
        WriteStaleFiles();
        var task = CreateTask(Compile(TestAssembly.FragmentSource("Billing", "{}", "{}", "")));
        task.Execute().Should().BeFalse();
        _engine.Errors.Should().ContainSingle().Which.Message.Should().StartWith("Oproto.Cedar:").And.Contain("PoliciesJson");
        FilesInOutputDirectory().Should().BeEmpty();
        task.WrittenFiles.Should().BeEmpty();
    }

    [Fact]
    public void CedarTypesWithAFragment_Succeed()
    {
        var source = "[Oproto.Cedar.CedarEntity] public class Invoice { } " + TestAssembly.FragmentSource("Billing", "{}", "{}");
        CreateTask(Compile(source)).Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().HaveCount(2);
    }
    [Fact]
    public void MissingAssembly_IsOneErrorAndLeavesNoFiles()
    {
        WriteStaleFiles();
        CreateTask(_directory.Combine("missing.dll")).Execute().Should().BeFalse();
        _engine.Errors.Should().ContainSingle().Which.Message.Should().StartWith("Oproto.Cedar:").And.Contain("missing.dll");
        FilesInOutputDirectory().Should().BeEmpty();
    }
    [Fact]
    public void FileThatIsNotAnAssembly_IsOneErrorAndLeavesNoFiles()
    {
        var path = _directory.Combine("text.dll");
        File.WriteAllText(path, "this is not a portable executable");
        WriteStaleFiles();
        CreateTask(path).Execute().Should().BeFalse();
        _engine.Errors.Should().ContainSingle().Which.Message.Should().StartWith("Oproto.Cedar:");
        FilesInOutputDirectory().Should().BeEmpty();
    }
    [Theory]
    [InlineData("", "{}", "SchemaJson")]
    [InlineData(null, "{}", "SchemaJson")]
    [InlineData("{}", "", "ExternalsJson")]
    [InlineData("{}", null, "ExternalsJson")]
    public void FragmentWithAnEmptyValue_IsOneErrorAndLeavesNoFiles(string? schema, string? externals, string member)
    {
        WriteStaleFiles();
        CreateTask(CompileFragment(schema, externals)).Execute().Should().BeFalse();
        _engine.Errors.Should().ContainSingle().Which.Message.Should().StartWith("Oproto.Cedar:").And.Contain(member);
        FilesInOutputDirectory().Should().BeEmpty();
    }

    [Theory]
    [InlineData("Subject.Cedar.Generated")]
    [InlineData("Custom.Name")]
    [InlineData("A")]
    [InlineData("Oproto.Cedar.Generated")]
    public void FragmentIsFoundInAnyNamespace(string generatedNamespace)
    {
        var source = "[Oproto.Cedar.CedarEntity] public class Invoice { } "
            + TestAssembly.FragmentSource("Billing", "{\"a\":1}", "{\"b\":2}", generatedNamespace: generatedNamespace);
        CreateTask(Compile(source)).Execute().Should().BeTrue();
        File.ReadAllText(Path.Combine(OutputDirectory, SchemaFile)).Should().Be("{\"a\":1}\n");
        _engine.Errors.Should().BeEmpty();
    }

    [Fact]
    public void FragmentInTheGlobalNamespace_IsFound()
    {
        // A class in the global namespace: the generator never emits it, but the lookup must not need a namespace.
        var source = "internal static class CedarFragment { public const string Namespace = \"Billing\"; public const string SchemaJson = \"{}\"; public const string ExternalsJson = \"{}\"; }";
        CreateTask(Compile(source)).Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().HaveCount(2);
    }

    [Fact]
    public void MoreThanOneFragment_IsOneErrorThatNamesTheNamespacesAndLeavesNoFiles()
    {
        WriteStaleFiles();
        var source = TestAssembly.FragmentSource("Billing", "{}", "{}", generatedNamespace: "First.Cedar.Generated")
            + " " + TestAssembly.FragmentSource("Billing", "{}", "{}", generatedNamespace: "Second.Cedar.Generated");
        var task = CreateTask(Compile(source));
        task.Execute().Should().BeFalse();
        var message = _engine.Errors.Should().ContainSingle().Which.Message;
        message.Should().StartWith("Oproto.Cedar:").And.Contain("more than one CedarFragment").And.Contain("First.Cedar.Generated").And.Contain("Second.Cedar.Generated");
        FilesInOutputDirectory().Should().BeEmpty();
        task.WrittenFiles.Should().BeEmpty();
    }

    [Fact]
    public void ClassNamedCedarFragmentWithoutTheConstants_IsNotTheGeneratedOne()
    {
        // The project's own class of that name does not make the assembly a Cedar assembly and does not count as a second fragment.
        var source = "namespace Mine { public class CedarFragment { public int Value; } } "
            + TestAssembly.FragmentSource("Billing", "{\"a\":1}", "{\"b\":2}");
        CreateTask(Compile(source)).Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().HaveCount(2);
        _engine.Errors.Should().BeEmpty();
    }

    [Fact]
    public void NestedClassNamedCedarFragment_IsIgnored()
    {
        var source = "public class Outer { public static class CedarFragment { public const string SchemaJson = \"{}\"; } }";
        var task = CreateTask(Compile(source));
        task.Execute().Should().BeTrue();
        FilesInOutputDirectory().Should().BeEmpty();
        _engine.Errors.Should().BeEmpty();
    }
}
