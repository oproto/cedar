using System.Text.Json;

namespace Oproto.Cedar.Merge.Tool.UnitTests;

public class CedarCliTests
{
    private static string FakeCedar(TempFolder temp, string script)
    {
        var path = temp.Write("bin/cedar-fake", "#!/bin/sh\n" + script + "\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    [UnixFact]
    public void AFakeCedarThatAcceptsTheResultKeepsExitZeroAndReceivesTheDocumentedArguments()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing", policies: Fragments.Policies("Billing", "Billing", Fragments.Policy("p")));
        var log = temp.Combine("args.log");
        // Record the arguments and the content of the files, which exist only during the run.
        var cedar = FakeCedar(temp, "echo \"$@\" > '" + log + "'\ncp \"$3\" '" + temp.Combine("seen.schema.json") + "'\ncp \"$7\" '" + temp.Combine("seen.cedar") + "'\nexit 0");
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir, "--cedar-validate", "--cedar-path", cedar);

        result.ExitCode.Should().Be(0, result.Error);
        var arguments = File.ReadAllText(log);
        arguments.Should().StartWith("validate --schema ").And.Contain(" --schema-format json --policies ");
        File.ReadAllText(temp.Combine("seen.schema.json")).Should().Be(File.ReadAllText(Path.Combine(outDir, "merged.cedarschema.json")));
        File.ReadAllText(temp.Combine("seen.cedar")).Should().Be("permit (principal, action, resource);\n");
        var firstArgument = arguments.Split(' ')[2];
        File.Exists(firstArgument).Should().BeFalse("the temporary directory is deleted");
        File.Exists(Path.Combine(outDir, "merged.cedarschema.json")).Should().BeTrue();
    }

    [UnixFact]
    public void AFakeCedarThatRejectsTheResultGivesExitOneCedarm040AndNoSchemaFile()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing");
        var cedar = FakeCedar(temp, "echo 'out line'\necho 'policy0 is wrong' >&2\nexit 3");
        var outDir = temp.Combine("out");

        var result = Tool.Run("merge", "-i", temp.Combine("f"), "--output-dir", outDir, "--cedar-validate", "--cedar-path", cedar);

        result.ExitCode.Should().Be(1);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("error CEDARM040: ").And.Contain("policy0 is wrong");
        Directory.GetFiles(outDir).Select(Path.GetFileName).Should().Equal("merge-report.json");
        using var report = Tool.ReadReport(Path.Combine(outDir, "merge-report.json"));
        var diagnostic = report.RootElement.GetProperty("diagnostics")[0];
        diagnostic.GetProperty("code").GetString().Should().Be("CEDARM040");
        diagnostic.GetProperty("message").GetString().Should().Contain("exit code 3").And.Contain("out line").And.Contain("policy0 is wrong");
        diagnostic.GetProperty("sources").GetArrayLength().Should().Be(0);
        diagnostic.GetProperty("path").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [UnixFact]
    public void CedarValidationSettingsComeFromTheConfigToo()
    {
        using var temp = new TempFolder();
        temp.WriteSource("f", "Billing");
        var cedar = FakeCedar(temp, "exit 1");
        temp.Write("merge.json", "{\"inputs\":[\"f\"],\"output\":{\"directory\":\"out\"},\"cedar\":{\"validate\":true,\"path\":\"" + cedar.Replace("\\", "\\\\") + "\"}}");

        var result = Tool.Run("merge", "-c", temp.Combine("merge.json"));

        result.ExitCode.Should().Be(1);
        result.Error.Should().Contain("CEDARM040");
    }

    [CedarCliFact]
    public void TheRealCedarCliAcceptsTheMergeOfTheGeneratorExampleAndTheIdentityFixture()
    {
        using var temp = new TempFolder();
        var sources = temp.Combine("fragments");
        Directory.CreateDirectory(sources);
        var golden = Path.Combine(AppContext.BaseDirectory, "Golden");
        // The generator writes the files under <assembly>.<kind>.json, so the stem comes from the 'assembly' member.
        using var externals = JsonDocument.Parse(File.ReadAllText(Path.Combine(golden, "example.cedarexternals.json")));
        var assembly = externals.RootElement.GetProperty("assembly").GetString();
        foreach (var kind in new[] { "cedarschema", "cedarexternals", "cedarpolicies" })
        {
            File.Copy(Path.Combine(golden, "example." + kind + ".json"), Path.Combine(sources, assembly + "." + kind + ".json"));
        }

        var identity = temp.Combine("fragments/identity");
        Directory.CreateDirectory(identity);
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "identity")))
        {
            File.Copy(file, Path.Combine(identity, Path.GetFileName(file)));
        }

        string[] Run(string outName)
        {
            var result = Tool.Run("merge", "-i", sources, "--output-dir", temp.Combine(outName), "--put-schema-out", temp.Combine(outName + "/put-schema.json"), "--cedar-validate");
            result.ExitCode.Should().Be(0, result.Error);
            return Directory.GetFiles(temp.Combine(outName)).Order(StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + Convert.ToHexString(File.ReadAllBytes(f))).ToArray();
        }

        var first = Run("out1");
        var second = Run("out2");

        first.Should().HaveCount(4);
        second.Should().Equal(first);
    }
}
