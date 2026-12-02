using DocsValidate.Banned;
using DocsValidate.Cli;
using DocsValidate.Markdown;
namespace DocsValidate.Tests;

public sealed class BannedPatternTests : IDisposable
{
    static readonly string RepoRoot = FindRoot();
    static readonly string TestRulesPath = TestPaths.Sample("banned-patterns.test.json");
    static readonly List<BannedRule> Rules = BannedPatternCheck.LoadRules(TestRulesPath);
    readonly string _dir = Directory.CreateTempSubdirectory("docs-validate-banned").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    static string FindRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "Oproto.Cedar.sln"))) return d.FullName;
        throw new InvalidOperationException("repository root not found");
    }

    static List<BannedHit> Scan(string code, string lang = "csharp", string fenceFlags = "", string file = "docs/x.md") =>
        BannedPatternCheck.Scan(FenceExtractor.Extract(file, $"```{lang} {fenceFlags}\n{code}\n```\n"), Rules);

    // ---- rule files ----

    [Fact]
    public void RepositoryRuleFile_LoadsWithZeroRules() =>
        Assert.Empty(BannedPatternCheck.LoadRules(BannedPatternCheck.DefaultRulesPath(RepoRoot)));

    [Fact]
    public void EmptyRuleFile_IsAccepted()
    {
        var path = Path.Combine(_dir, "empty-rules.json");
        File.WriteAllText(path, "{ \"version\": 1, \"rules\": [] }");
        Assert.Empty(BannedPatternCheck.LoadRules(path));
    }

    [Fact]
    public void RuleFile_MissingEvidenceOrDuplicateId_IsAToolError()
    {
        var noEvidence = Path.Combine(_dir, "no-evidence.json");
        File.WriteAllText(noEvidence, "{ \"rules\": [ { \"id\": \"a\", \"regex\": \"x\" } ] }");
        Assert.Throws<DocsToolException>(() => BannedPatternCheck.LoadRules(noEvidence));
        var duplicate = Path.Combine(_dir, "duplicate.json");
        File.WriteAllText(duplicate, "{ \"rules\": [ { \"id\": \"a\", \"regex\": \"x\", \"evidence\": \"e\" }, { \"id\": \"a\", \"regex\": \"y\", \"evidence\": \"e\" } ] }");
        Assert.Throws<DocsToolException>(() => BannedPatternCheck.LoadRules(duplicate));
    }

    [Fact]
    public void TestRule_HasEvidenceAndAUsableRegex()
    {
        var rule = Assert.Single(Rules);
        Assert.Equal("removed-example-api", rule.Id);
        Assert.False(string.IsNullOrWhiteSpace(rule.Evidence));
        Assert.Empty(Scan("var a = 1;"));
    }

    // ---- scanning ----

    [Fact]
    public void RemovedApi_IsFlagged()
    {
        var hit = Assert.Single(Scan("var a = OldWidget.Create(1);"));
        Assert.Equal("removed-example-api", hit.RuleId);
    }

    [Theory]
    [InlineData("var a = Widget.Build(1);")]
    [InlineData("var a = NewOldWidget.Created(1);")]
    [InlineData("var a = OldWidget;")]
    public void CurrentApi_IsNotFlagged(string code) => Assert.Empty(Scan(code));

    [Fact]
    public void LineWithCrossMark_IsExempt()
    {
        var code = "// \u274C WRONG\nvar a = OldWidget.Create(1); // \u274C removed\nvar b = OldWidget.Create(2);";
        var hit = Assert.Single(Scan(code));
        Assert.Equal(4, hit.Line);
    }

    [Fact]
    public void SkipFence_IsExempt()
    {
        Assert.Empty(Scan("var a = OldWidget.Create(1);", fenceFlags: "skip"));
        var withComment = BannedPatternCheck.Scan(FenceExtractor.Extract("docs/x.md", "<!-- docs-test: skip -->\n```csharp\nvar a = OldWidget.Create(1);\n```\n"), Rules);
        Assert.Empty(withComment);
    }

    [Fact]
    public void DocumentationChangelog_IsExempt() =>
        Assert.Empty(Scan("var a = OldWidget.Create(1);", file: "docs/DOCUMENTATION_CHANGELOG.md"));

    [Fact]
    public void ProseOutsideFences_IsNotScanned()
    {
        var blocks = FenceExtractor.Extract("docs/x.md", "Do not call `OldWidget.Create(1)`.\n\n```csharp\nvar a = 1;\n```\n");
        Assert.Empty(BannedPatternCheck.Scan(blocks, Rules));
    }

    [Fact]
    public void HitLine_IsTheMarkdownLine()
    {
        var blocks = FenceExtractor.Extract("docs/x.md", "# T\n\ntext\n\n```csharp\nvar a = 1;\nvar b = OldWidget.Create(1);\n```\n");
        var hit = Assert.Single(BannedPatternCheck.Scan(blocks, Rules));
        Assert.Equal(7, hit.Line);
        Assert.Equal("var b = OldWidget.Create(1);", hit.MatchedLine);
    }

    [Fact]
    public void Key_DoesNotDependOnLineNumber()
    {
        var a = Scan("var b = OldWidget.Create(1);").Single();
        var blocks = FenceExtractor.Extract("docs/x.md", "# A new heading\n\n\n```csharp\n\nvar b = OldWidget.Create(1);\n```\n");
        var b = Assert.Single(BannedPatternCheck.Scan(blocks, Rules));
        Assert.NotEqual(a.Line, b.Line);
        Assert.Equal(a.Key, b.Key);
    }

    [Fact]
    public void ReferenceSteeringDocument_HasNoHits()
    {
        var path = Path.Combine(RepoRoot, ".kiro", "steering", "cedar.md");
        var blocks = FenceExtractor.ExtractFiles(RepoRoot, new[] { path });
        Assert.Empty(BannedPatternCheck.Scan(blocks, Rules));
        Assert.True(BannedPatternCheck.IsReferenceFile(".kiro/steering/cedar.md"));
    }

    // ---- command and ratchet ----

    string Write(string name, string content)
    {
        var full = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    BannedRequest Request(IEnumerable<string> files, bool update = false, string? rulesPath = null) => new()
    {
        Root = _dir,
        Paths = files.Select(f => Path.Combine(_dir, f)).ToList(),
        RulesPath = rulesPath ?? TestRulesPath,
        AllowlistPath = Path.Combine(_dir, "banned-allow.json"),
        ResultsPath = Path.Combine(_dir, "banned-results.json"),
        UpdateAllowlist = update,
    };

    (int Exit, string Output) Run(BannedRequest req)
    {
        var output = new StringWriter();
        return (BannedCommand.Run(req, output), output.ToString());
    }

    const string Bad = "```csharp\nvar a = OldWidget.Create(1);\n```\n";

    [Fact]
    public void Command_ListsHitsPerRule_AndFailsWithAnEmptyAllowlist()
    {
        Write("a.md", "# A\n\n" + Bad);
        var (exit, output) = Run(Request(new[] { "a.md" }));
        Assert.Equal(1, exit);
        Assert.Contains("removed-example-api: 1 hit(s)", output);
        Assert.Contains("NEW a.md:4", output);
    }

    [Fact]
    public void Command_WithTheRepositoryRuleFile_PassesAnyDocument()
    {
        Write("a.md", "# A\n\n" + Bad);
        var (exit, output) = Run(Request(new[] { "a.md" }, rulesPath: BannedPatternCheck.DefaultRulesPath(RepoRoot)));
        Assert.Equal(0, exit);
        Assert.Contains("0 rules", output);
    }

    [Fact]
    public void Command_KnownHitPasses_NewHitFails_FixedHitIsStale()
    {
        Write("a.md", Bad);
        Assert.Equal(0, Run(Request(new[] { "a.md" }, update: true)).Exit);
        Assert.Equal(0, Run(Request(new[] { "a.md" })).Exit);
        Write("a.md", "intro\n\n" + Bad + "\n```csharp\nvar k = OldWidget.Create(2);\n```\n");
        var (exit, output) = Run(Request(new[] { "a.md" }));
        Assert.Equal(1, exit);
        Assert.Contains("NEW", output);
        Write("a.md", "```csharp\nvar a = Widget.Build(1);\n```\n");
        var (exit2, output2) = Run(Request(new[] { "a.md" }));
        Assert.Equal(0, exit2);
        Assert.Contains("1 stale", output2);
    }

    [Fact]
    public void Command_HitsInTheReferenceDocument_AreNeverAllowlisted()
    {
        var rel = Path.Combine(".kiro", "steering", "cedar.md");
        Write(rel, Bad);
        Assert.Equal(1, Run(Request(new[] { rel }, update: true)).Exit);
        Assert.False(File.Exists(Path.Combine(_dir, "banned-allow.json")));
        Assert.Equal(1, Run(Request(new[] { rel })).Exit);
    }
}
