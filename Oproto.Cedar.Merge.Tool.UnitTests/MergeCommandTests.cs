using System.Text;
using System.Text.Json;

namespace Oproto.Cedar.Merge.Tool.UnitTests;

public class MergeCommandTests
{
    private static readonly string[] Names = { "merged.cedarschema.json", "merged.cedarpolicies.json", "merge-report.json" };

    private static TempFolder TwoSources(out string fragments)
    {
        var temp = new TempFolder();
        temp.WriteSource("fragments", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy("billing-all")));
        temp.WriteSource("fragments", "Identity");
        fragments = temp.Combine("fragments");
        return temp;
    }

    // ---- success -------------------------------------------------------------------------------------------

    [Fact]
    public void FolderInputMergesAndWritesTheDefaultFilesOfTheOutputDirectory()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "--input", fragments, "--output-dir", outDir);

        result.ExitCode.Should().Be(0, result.Error);
        result.Error.Should().BeEmpty();
        result.Output.Should().StartWith("Merge succeeded: sources 2, namespaces 2, entity types 2");
        result.Output.TrimEnd().Should().NotContain("\n");
        Directory.GetFiles(outDir).Select(Path.GetFileName).Order().Should().Equal(Names.Order());
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, Names[0])));
        schema.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("Billing", "Identity");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, Names[1])));
        manifest.RootElement.GetProperty("policies")[0].GetProperty("name").GetString().Should().Be("billing-all");
        using var report = Tool.ReadReport(Path.Combine(outDir, Names[2]));
        report.RootElement.GetProperty("succeeded").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public void FilesAreUtf8WithoutBomLfAndOneTrailingNewline()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        Tool.Run("merge", "-i", fragments, "--output-dir", outDir).ExitCode.Should().Be(0);

        foreach (var name in Names)
        {
            var bytes = File.ReadAllBytes(Path.Combine(outDir, name));
            bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
            var text = Encoding.UTF8.GetString(bytes);
            text.Should().NotContain("\r");
            text.Should().EndWith("}\n").And.NotEndWith("\n\n");
        }
    }

    [Fact]
    public void ValueOptionsAcceptTheEqualsForm()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "--input=" + fragments, "--output-dir=" + outDir, "--max-templates=3");

        result.ExitCode.Should().Be(0, result.Error);
        File.Exists(Path.Combine(outDir, Names[0])).Should().BeTrue();
    }

    [Fact]
    public void SingleOutputOptionsWriteOnlyThoseFilesAndCreateParentFolders()
    {
        using var temp = TwoSources(out var fragments);
        var schema = temp.Combine("a/b/schema.json");

        var result = Tool.Run("merge", "-i", fragments, "--schema-out", schema);

        result.ExitCode.Should().Be(0, result.Error);
        File.Exists(schema).Should().BeTrue();
        Directory.GetFiles(temp.Combine("a"), "*", SearchOption.AllDirectories).Should().ContainSingle();
    }

    [Fact]
    public void PutSchemaIsOffByDefaultAndWrapsTheCompactSchemaWhenRequested()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");
        Tool.Run("merge", "-i", fragments, "--output-dir", outDir).ExitCode.Should().Be(0);
        Directory.GetFiles(outDir).Should().NotContain(f => f.Contains("put", StringComparison.OrdinalIgnoreCase));

        var putSchema = temp.Combine("put/put-schema.json");
        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--put-schema-out", putSchema);

        result.ExitCode.Should().Be(0, result.Error);
        using var wrapper = JsonDocument.Parse(File.ReadAllText(putSchema));
        var cedarJson = wrapper.RootElement.GetProperty("cedarJson").GetString()!;
        cedarJson.Should().NotContain("\n").And.NotContain(" ");
        using var inner = JsonDocument.Parse(cedarJson);
        using var merged = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, Names[0])));
        inner.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal(merged.RootElement.EnumerateObject().Select(p => p.Name));
        inner.RootElement.GetProperty("Billing").GetProperty("entityTypes").GetProperty("Thing").ValueKind.Should().Be(JsonValueKind.Object);
    }

    [Fact]
    public void WarningsAreWrittenToStderrAndTheExitCodeStaysZero()
    {
        using var temp = new TempFolder();
        temp.WriteSource("fragments", "Billing", assembly: "SomethingElse");
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("fragments"), "--output-dir", outDir);

        result.ExitCode.Should().Be(0);
        result.Error.Should().StartWith("warning CEDARM101: ");
        result.Output.Should().Contain("warnings 1");
        File.Exists(Path.Combine(outDir, Names[0])).Should().BeTrue();
    }

    private static int SchemaBytesOf(TempFolder temp, string fragments)
    {
        var probe = Tool.Run("merge", "-i", fragments, "--report-out", temp.Combine("probe.json"));
        probe.ExitCode.Should().Be(0, probe.Error);
        using var report = Tool.ReadReport(temp.Combine("probe.json"));
        return report.RootElement.GetProperty("counts").GetProperty("schemaBytes").GetInt32();
    }
    [Fact]
    public void SchemaSizeWarningIsReportedPrintedAndCounted()
    {
        using var temp = new TempFolder();
        temp.WriteSource("fragments", "Billing");
        var fragments = temp.Combine("fragments");
        var size = SchemaBytesOf(temp, fragments);
        var outDir = temp.Combine("out");
        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--max-schema-bytes", size.ToString());
        result.ExitCode.Should().Be(0, result.Error);
        result.Error.Should().StartWith("warning CEDARM102: ");
        result.Output.Should().Contain("warnings 1");
        using var report = Tool.ReadReport(Path.Combine(outDir, Names[2]));
        report.RootElement.GetProperty("diagnostics").EnumerateArray().Select(d => d.GetProperty("code").GetString()).Should().Equal("CEDARM102");
        File.Exists(Path.Combine(outDir, Names[0])).Should().BeTrue();
        var again = Tool.Run("merge", "-i", fragments, "--output-dir", temp.Combine("out2"), "--max-schema-bytes", size.ToString());
        again.Error.Should().Be(result.Error);
        again.Output.Should().Be(result.Output);
    }
    [Theory]
    [InlineData("0")]
    [InlineData("50")]
    [InlineData("100")]
    public void SchemaSizeWarningPercentIsAcceptedOnTheCommandLine(string percent)
    {
        using var temp = new TempFolder();
        temp.WriteSource("fragments", "Billing");
        var fragments = temp.Combine("fragments");
        var size = SchemaBytesOf(temp, fragments);
        var result = Tool.Run("merge", "-i", fragments, "--output-dir", temp.Combine("out"), "--max-schema-bytes", (size * 2 - 1).ToString(), "--schema-size-warning-percent", percent);
        result.ExitCode.Should().Be(0, result.Error);
        // size * 100 >= (2 * size - 1) * percent holds for 50 only.
        result.Output.Should().Contain(percent == "50" ? "warnings 1" : "warnings 0");
    }
    [Fact]
    public void SchemaSizeWarningPercentOfTheConfigIsUsedAndTheCommandLineWins()
    {
        using var temp = new TempFolder();
        temp.WriteSource("fragments", "Billing");
        var fragments = temp.Combine("fragments");
        var size = SchemaBytesOf(temp, fragments);
        var config = temp.Write("merge.json", "{\"limits\":{\"schemaSizeWarningPercent\":0}}");
        var fromConfig = Tool.Run("merge", "-c", config, "-i", fragments, "--output-dir", temp.Combine("o1"), "--max-schema-bytes", size.ToString());
        fromConfig.ExitCode.Should().Be(0, fromConfig.Error);
        fromConfig.Output.Should().Contain("warnings 0");
        var overridden = Tool.Run("merge", "-c", config, "-i", fragments, "--output-dir", temp.Combine("o2"), "--max-schema-bytes", size.ToString(), "--schema-size-warning-percent", "50");
        overridden.Output.Should().Contain("warnings 1");
        var configOn = temp.Write("on.json", "{\"limits\":{\"schemaSizeWarningPercent\":50}}");
        var enabled = Tool.Run("merge", "-c", configOn, "-i", fragments, "--output-dir", temp.Combine("o3"), "--max-schema-bytes", size.ToString());
        enabled.Output.Should().Contain("warnings 1");
    }
    [Fact]
    public void ExcludeSkipsMatchingFiles()
    {
        using var temp = TwoSources(out var fragments);
        temp.WriteSource("fragments/obj", "Junk");
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", fragments, "--exclude", "obj/**", "--output-dir", outDir);

        result.ExitCode.Should().Be(0, result.Error);
        result.Output.Should().Contain("sources 2");
    }

    [Fact]
    public void MaxLimitOverridesChangeTheProfile()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--max-namespaces", "2");

        result.ExitCode.Should().Be(0, result.Error);
    }

    // ---- config --------------------------------------------------------------------------------------------

    [Fact]
    public void ConfigPathsAreResolvedAgainstTheConfigFolder()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.WriteSource("billing2/bin/cedar", "Other");
        temp.Write("cfg/merge.json", """
            {
              "inputs": ["../frags"],
              "sources": [{ "name": "extra", "path": "../billing2" }],
              "output": { "directory": "out", "putSchema": "out/put.json" }
            }
            """);

        var result = Tool.Run("merge", "--config", temp.Combine("cfg/merge.json"));

        result.ExitCode.Should().Be(0, result.Error);
        result.Output.Should().Contain("sources 2");
        File.Exists(temp.Combine("cfg/out/merged.cedarschema.json")).Should().BeTrue();
        File.Exists(temp.Combine("cfg/out/put.json")).Should().BeTrue();
        using var report = Tool.ReadReport(temp.Combine("cfg/out/merge-report.json"));
        report.RootElement.GetProperty("sources").EnumerateArray().Select(s => s.GetProperty("name").GetString())
            .Should().Equal("Billing", "extra");
    }

    [Fact]
    public void CliScalarsOverrideTheConfig()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.Write("cfg/merge.json", "{\"inputs\":[\"../frags\"],\"output\":{\"directory\":\"cfgout\"},\"limits\":{\"maxNamespaces\":0}}");
        var cliOut = temp.Combine("cliout");

        var result = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"), "--output-dir", cliOut, "--max-namespaces", "5");

        result.ExitCode.Should().Be(0, result.Error);
        File.Exists(Path.Combine(cliOut, Names[0])).Should().BeTrue();
        Directory.Exists(temp.Combine("cfg/cfgout")).Should().BeFalse();
    }

    [Fact]
    public void ConfigLimitsApplyWhenTheCommandLineDoesNotOverrideThem()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.Write("cfg/merge.json", "{\"inputs\":[\"../frags\"],\"output\":{\"report\":\"r.json\"},\"limits\":{\"maxNamespaces\":0}}");

        var result = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"));

        result.ExitCode.Should().Be(1);
        result.Error.Should().Contain("CEDARM032");
    }

    [Fact]
    public void CliInputReplacesTheConfigInputs()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.WriteSource("cliFrags", "Identity");
        temp.Write("cfg/merge.json", "{\"inputs\":[\"../frags\"],\"output\":{\"directory\":\"out\"}}");

        var result = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"), "-i", temp.Combine("cliFrags"));

        result.ExitCode.Should().Be(0, result.Error);
        using var schema = JsonDocument.Parse(File.ReadAllText(temp.Combine("cfg/out/merged.cedarschema.json")));
        schema.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("Identity");
    }

    [Fact]
    public void CliExcludeReplacesTheConfigExclude()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.WriteSource("frags/obj", "Junk");
        temp.Write("cfg/merge.json", "{\"inputs\":[\"../frags\"],\"exclude\":[\"Billing.*\"],\"output\":{\"directory\":\"out\"}}");

        var result = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"), "--exclude", "obj/**");

        result.ExitCode.Should().Be(0, result.Error);
        result.Output.Should().Contain("sources 1");
    }

    [Fact]
    public void ASourceReachedThroughInputAndSourcesIsUsedOnceUnderTheConfigName()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing");
        temp.Write("merge.json", "{\"inputs\":[\"frags\"],\"sources\":[{\"name\":\"billing-team\",\"path\":\"frags\"}],\"output\":{\"report\":\"r.json\"}}");

        var result = Tool.Run("merge", "-c", temp.Combine("merge.json"));

        result.ExitCode.Should().Be(0, result.Error);
        using var report = Tool.ReadReport(temp.Combine("r.json"));
        report.RootElement.GetProperty("sources").EnumerateArray().Select(s => s.GetProperty("name").GetString()).Should().Equal("billing-team");
    }

    // ---- exit 1 --------------------------------------------------------------------------------------------

    private static void AssertOnlyReport(TempFolder temp, string outDir, string code)
    {
        Directory.GetFiles(outDir).Select(Path.GetFileName).Should().Equal("merge-report.json");
        using var report = Tool.ReadReport(Path.Combine(outDir, "merge-report.json"));
        report.RootElement.GetProperty("succeeded").GetBoolean().Should().BeFalse();
        report.RootElement.GetProperty("diagnostics").EnumerateArray().Select(d => d.GetProperty("code").GetString()).Should().Contain(code);
        temp.Should().NotBeNull();
    }

    [Fact]
    public void AConflictExitsOneAndWritesOnlyTheReport()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f/a", "A", entities: Fragments.Entity("Thing")).Should().NotBeNull();
        temp.Write("f/a/A.cedarschema.json", "{\"Shared\":{\"entityTypes\":{\"Thing\":{}},\"actions\":{}}}");
        temp.Write("f/b/B.cedarschema.json", "{\"Shared\":{\"entityTypes\":{\"Thing\":{\"shape\":{\"type\":\"Record\",\"attributes\":{}}}},\"actions\":{}}}");
        temp.Write("f/b/B.cedarexternals.json", Fragments.Externals("Shared", "B"));
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir);

        result.ExitCode.Should().Be(1);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("error CEDARM010: ").And.Contain("[sources: a, b]").And.Contain("[path: /Shared/entityTypes/Thing]");
        AssertOnlyReport(temp, outDir, "CEDARM010");
    }

    [Fact]
    public void AnUnresolvedStubExitsOne()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing", externals: Fragments.Externals("Billing", "Billing", "{\"name\":\"Identity::Tenant\"}"));
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir);

        result.ExitCode.Should().Be(1);
        result.Error.Should().Contain("error CEDARM020: ").And.Contain("Identity::Tenant");
        AssertOnlyReport(temp, outDir, "CEDARM020");
    }

    [Fact]
    public void APolicyNameWithAnInvalidCharacterExitsOneAndWritesOnlyTheReport()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy("bad name.v1")));
        var outDir = temp.Combine("out");
        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir, "--put-schema-out", temp.Combine("out/put.json"));
        result.ExitCode.Should().Be(1);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("error CEDARM035: ").And.Contain("'bad name.v1'").And.Contain("[sources: Billing]").And.Contain("[path: /policies/bad name.v1]");
        AssertOnlyReport(temp, outDir, "CEDARM035");
        using var report = Tool.ReadReport(Path.Combine(outDir, "merge-report.json"));
        var entry = report.RootElement.GetProperty("diagnostics").EnumerateArray().Single(d => d.GetProperty("code").GetString() == "CEDARM035");
        entry.GetProperty("severity").GetString().Should().Be("error");
        entry.GetProperty("path").GetString().Should().Be("/policies/bad name.v1");
        entry.GetProperty("sources").EnumerateArray().Select(x => x.GetString()).Should().Equal("Billing");
        entry.GetProperty("message").GetString().Should().Contain("(U+0020)").And.Contain("(U+002E)");
    }
    [Fact]
    public void MaxPolicyNameLengthOptionChangesTheLimit()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy(new string('a', 146))));
        var tooLong = Tool.Run("merge", "-i", temp.Combine("f"), "--report-out", temp.Combine("r1.json"));
        tooLong.ExitCode.Should().Be(1);
        tooLong.Error.Should().Contain("CEDARM035").And.Contain("146 characters").And.Contain("limit of 145");
        var raised = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", temp.Combine("out"), "--max-policy-name-length", "146");
        raised.ExitCode.Should().Be(0, raised.Error);
        var lowered = Tool.Run("merge", "-i", temp.Combine("f"), "--report-out", temp.Combine("r2.json"), "--max-policy-name-length=10");
        lowered.ExitCode.Should().Be(1);
        lowered.Error.Should().Contain("limit of 10");
    }
    [Fact]
    public void MaxPolicyNameLengthConfigKeyAppliesAndTheCommandLineOverridesIt()
    {
        using var temp = new TempFolder();
        temp.WriteSource("frags", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy("abcdef")));
        temp.Write("cfg/merge.json", "{\"inputs\":[\"../frags\"],\"output\":{\"report\":\"r.json\"},\"limits\":{\"maxPolicyNameLength\":5}}");
        var fromConfig = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"));
        fromConfig.ExitCode.Should().Be(1);
        fromConfig.Error.Should().Contain("CEDARM035").And.Contain("limit of 5");
        var overridden = Tool.Run("merge", "-c", temp.Combine("cfg/merge.json"), "--max-policy-name-length", "6");
        overridden.ExitCode.Should().Be(0, overridden.Error);
    }
    [Fact]
    public void AProfileLimitExitsOne()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--max-schema-bytes", "10");

        result.ExitCode.Should().Be(1);
        AssertOnlyReport(temp, outDir, "CEDARM031");
    }

    [Fact]
    public void ABadFormatVersionExitsOne()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing", externals: Fragments.Externals("Billing", "Billing").Replace("\"formatVersion\":1", "\"formatVersion\":2"));
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir, "--put-schema-out", temp.Combine("out/put.json"));

        result.ExitCode.Should().Be(1);
        AssertOnlyReport(temp, outDir, "CEDARM004");
    }

    [Fact]
    public void AnUnpairedFileExitsOne()
    {
        using var temp = TwoSources(out var fragments);
        File.Delete(Path.Combine(fragments, "Identity.cedarexternals.json"));
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir);

        result.ExitCode.Should().Be(1);
        AssertOnlyReport(temp, outDir, "CEDARM002");
    }

    [Fact]
    public void AFailedMergeKeepsExistingOutputFiles()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");
        Tool.Run("merge", "-i", fragments, "--output-dir", outDir).ExitCode.Should().Be(0);
        var before = File.ReadAllBytes(Path.Combine(outDir, Names[0]));

        var result = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--max-schema-bytes", "10");

        result.ExitCode.Should().Be(1);
        File.ReadAllBytes(Path.Combine(outDir, Names[0])).Should().Equal(before);
        File.Exists(Path.Combine(outDir, Names[1])).Should().BeTrue();
    }

    [Fact]
    public void AFailedMergeWithoutAReportPathWritesNothing()
    {
        using var temp = TwoSources(out var fragments);
        var schema = temp.Combine("out/schema.json");

        var result = Tool.Run("merge", "-i", fragments, "--schema-out", schema, "--max-schema-bytes", "10");

        result.ExitCode.Should().Be(1);
        Directory.Exists(temp.Combine("out")).Should().BeFalse();
    }

    // ---- exit 2 --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("--bogus")]
    [InlineData("--input")]
    [InlineData("--max-templates", "many")]
    [InlineData("--max-policy-name-length", "long")]
    [InlineData("--max-policy-name-length", "-1")]
    [InlineData("--schema-size-warning-percent", "101")]
    [InlineData("--schema-size-warning-percent", "-1")]
    [InlineData("--schema-size-warning-percent", "abc")]
    [InlineData("--schema-size-warning-percent=")]
    [InlineData("--cedar-validate=yes")]
    [InlineData("positional")]
    [InlineData("--profile", "nope")]
    public void UsageErrorsExitTwoAndWriteNothing(params string[] extra)
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");
        var args = new[] { "merge", "-i", fragments, "--output-dir", outDir }.Concat(extra).ToArray();

        var result = Tool.Run(args);

        result.ExitCode.Should().Be(2);
        result.Error.Should().StartWith("error: ");
        result.Output.Should().BeEmpty();
        Directory.Exists(outDir).Should().BeFalse();
    }

    [Fact]
    public void AMissingInputFolderExitsTwo()
    {
        using var temp = new TempFolder();

        var result = Tool.Run("merge", "-i", temp.Combine("missing"), "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("does not exist");
        Directory.Exists(temp.Combine("out")).Should().BeFalse();
    }

    [Theory]
    [InlineData("{\"inputz\":[]}", "inputz")]
    [InlineData("{\"output\":{\"dir\":\"x\"}}", "output.dir")]
    [InlineData("{\"limits\":{\"maxTemplates\":-1}}", "limits.maxTemplates")]
    [InlineData("{\"limits\":{\"maxPolicyNameLength\":-1}}", "limits.maxPolicyNameLength")]
    [InlineData("{\"limits\":{\"schemaSizeWarningPercent\":101}}", "limits.schemaSizeWarningPercent")]
    [InlineData("{\"limits\":{\"schemaSizeWarningPercent\":\"x\"}}", "limits.schemaSizeWarningPercent")]
    [InlineData("{\"limits\":{\"schemaSizeWarningPercent\":1.5}}", "limits.schemaSizeWarningPercent")]
    [InlineData("{\"limits\":{\"maxPolicyNameLength\":\"long\"}}", "limits.maxPolicyNameLength")]
    [InlineData("{\"sources\":[{\"name\":\"a\"}]}", "'name' and 'path'")]
    [InlineData("{\"cedar\":{\"validate\":\"yes\"}}", "cedar.validate")]
    [InlineData("{\"inputs\":\"x\"}", "inputs")]
    [InlineData("{ not json", "not valid JSON")]
    [InlineData("{\"inputs\":[],\"inputs\":[]}", "not valid JSON")]
    [InlineData("{\"limits\":{\"maxTemplates\":1,\"maxTemplates\":2}}", "Duplicate member name 'maxTemplates'")]
    [InlineData("{\"sources\":[{\"name\":\"a\",\"path\":\"x\",\"path\":\"y\"}]}", "Duplicate member name 'path'")]
    public void ABadConfigExitsTwo(string config, string fragment)
    {
        using var temp = new TempFolder();
        var path = temp.Write("merge.json", config);

        var result = Tool.Run("merge", "-c", path, "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain(fragment);
        Directory.Exists(temp.Combine("out")).Should().BeFalse();
    }

    [Fact]
    public void AMissingConfigFileExitsTwo()
    {
        using var temp = new TempFolder();

        var result = Tool.Run("merge", "-c", temp.Combine("nope.json"), "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("Cannot read the config file");
    }

    [Fact]
    public void NoSourcesFoundExitsTwo()
    {
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.Combine("empty"));
        temp.Write("empty/readme.json", "{}");

        var result = Tool.Run("merge", "-i", temp.Combine("empty"), "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("No sources found");
        Directory.Exists(temp.Combine("out")).Should().BeFalse();
    }

    [Fact]
    public void NoInputExitsTwo()
    {
        using var temp = new TempFolder();

        var result = Tool.Run("merge", "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("No input");
    }

    [Fact]
    public void DuplicateSourceNamesExitTwo()
    {
        using var temp = new TempFolder();
        temp.WriteSource("one", "Billing");
        temp.WriteSource("two", "Billing");

        var result = Tool.Run("merge", "-i", temp.Combine("one"), "-i", temp.Combine("two"), "--output-dir", temp.Combine("out"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("unique").And.Contain("'Billing'");
        Directory.Exists(temp.Combine("out")).Should().BeFalse();
    }

    [Fact]
    public void AConfigSourceFolderWithTwoSourcesExitsTwo()
    {
        using var temp = TwoSources(out var fragments);
        temp.Write("merge.json", "{\"sources\":[{\"name\":\"all\",\"path\":\"fragments\"}],\"output\":{\"directory\":\"out\"}}");

        var result = Tool.Run("merge", "-c", temp.Combine("merge.json"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("exactly one");
        fragments.Should().NotBeEmpty();
    }

    [Fact]
    public void NoOutputConfiguredExitsTwo()
    {
        using var temp = TwoSources(out var fragments);

        var result = Tool.Run("merge", "-i", fragments);

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("No output configured");
    }

    [Fact]
    public void TwoOutputsWithTheSamePathExitTwo()
    {
        using var temp = TwoSources(out var fragments);
        var path = temp.Combine("x.json");

        var result = Tool.Run("merge", "-i", fragments, "--schema-out", path, "--report-out", path);

        result.ExitCode.Should().Be(2);
        File.Exists(path).Should().BeFalse();
    }

    [Fact]
    public void AnUnwritableOutputExitsTwoAndLeavesNoOtherFile()
    {
        using var temp = TwoSources(out var fragments);
        temp.Write("blocker", "a file, not a folder");
        var report = temp.Combine("out/report.json");

        var result = Tool.Run("merge", "-i", fragments, "--report-out", report, "--schema-out", temp.Combine("blocker/schema.json"));

        result.ExitCode.Should().Be(2);
        result.Error.Should().Contain("Cannot write");
        File.Exists(report).Should().BeFalse();
        Directory.GetFiles(temp.Combine("out")).Should().BeEmpty();
    }

    [Fact]
    public void CedarValidateWithAMissingBinaryExitsTwoAndWritesNothing()
    {
        using var temp = TwoSources(out var fragments);
        var outDir = temp.Combine("out");

        var byPath = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--cedar-validate", "--cedar-path", temp.Combine("no-such-cedar"));
        var byName = Tool.Run("merge", "-i", fragments, "--output-dir", outDir, "--cedar-validate", "--cedar-path", "cedar-binary-that-does-not-exist");

        byPath.ExitCode.Should().Be(2);
        byPath.Error.Should().Contain("does not exist");
        byName.ExitCode.Should().Be(2);
        byName.Error.Should().Contain("not found on PATH");
        Directory.Exists(outDir).Should().BeFalse();
    }

    // ---- determinism ---------------------------------------------------------------------------------------

    [Fact]
    public void RepeatedRunsAndInputOrdersGiveByteIdenticalFiles()
    {
        using var temp = new TempFolder();
        temp.WriteSource("a", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy("p1") + "," + Fragments.Policy("p0")));
        temp.WriteSource("b", "Identity");
        string[] Run(string outName, params string[] inputs)
        {
            var args = new List<string> { "merge", "--output-dir", temp.Combine(outName), "--put-schema-out", temp.Combine(outName + "/put.json") };
            foreach (var input in inputs)
            {
                args.Add("-i");
                args.Add(temp.Combine(input));
            }

            Tool.Run(args.ToArray()).ExitCode.Should().Be(0);
            return Directory.GetFiles(temp.Combine(outName)).Order(StringComparer.Ordinal).Select(f => Convert.ToHexString(File.ReadAllBytes(f)) + Path.GetFileName(f)).ToArray();
        }

        var first = Run("out1", "a", "b");
        var second = Run("out2", "a", "b");
        var swapped = Run("out3", "b", "a");

        second.Should().Equal(first);
        swapped.Should().Equal(first);
    }
}
