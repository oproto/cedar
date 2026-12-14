using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>
/// The pipeline models are value-equatable, so an edit that does not change a Cedar declaration must not make the
/// generator redo its work. These tests read the step run reasons that the driver records when step tracking is on.
/// </summary>
public class IncrementalityTests
{
    private static readonly string[] Steps =
    {
        TrackingNames.Entities,
        TrackingNames.Records,
        TrackingNames.Externals,
        TrackingNames.Namespace,
        TrackingNames.Fragment,
    };

    // Runs the generator on the first compilation, then on the second, and returns the result of the second run.
    private static GeneratorRunResult RunTwice(Compilation first, Compilation second)
    {
        var driver = GeneratorHarness.CreateDriver(trackSteps: true);
        driver = driver.RunGenerators(first);
        driver = driver.RunGenerators(second);
        return driver.GetRunResult().Results[0];
    }

    private static IReadOnlyList<IncrementalStepRunReason> Reasons(GeneratorRunResult result, string step) =>
        result.TrackedSteps[step].SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();

    private static IReadOnlyList<IncrementalStepRunReason> OutputReasons(GeneratorRunResult result) =>
        result.TrackedOutputSteps.Values.SelectMany(steps => steps).SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();

    // A compilation of one file, and the same compilation after the text of that file was replaced.
    private static (CSharpCompilation Original, CSharpCompilation Edited) Edit(string original, string edited)
    {
        var first = GeneratorHarness.CreateCompilation(original);
        var tree = CSharpSyntaxTree.ParseText(edited, GeneratorHarness.DefaultParseOptions, path: first.SyntaxTrees.Single().FilePath);
        return (first, first.ReplaceSyntaxTree(first.SyntaxTrees.Single(), tree));
    }

    private static readonly IncrementalStepRunReason[] Reused = { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged };

    [Fact]
    public void RunningAgainOnTheSameCompilation_ReusesEveryStep()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.Invoice);

        var result = RunTwice(compilation, compilation);

        foreach (var step in Steps)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached, step);
        }

        OutputReasons(result).Should().NotBeEmpty();
        OutputReasons(result).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void AddingAnUnrelatedFile_LeavesTheEntityTransformsAndTheOutputUnchanged()
    {
        var first = GeneratorHarness.CreateCompilation(Sources.Invoice);
        var second = first.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public class Unrelated { }", GeneratorHarness.DefaultParseOptions, path: "Unrelated.cs"));

        var result = RunTwice(first, second);

        foreach (var step in Steps)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => Reused.Contains(reason), step);
        }

        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void EditingAnUnrelatedMethodBody_ProducesEqualModels()
    {
        // The syntax tree changes, and the method comes after every Cedar declaration, so no position moves. The models hold
        // no symbols, so they compare equal and nothing after the transforms is redone.
        const string unrelated = "\npublic class Util { public int Combine(int a, int b) => a + b; }\n";
        var (first, second) = Edit(Sources.Invoice + unrelated, Sources.Invoice + unrelated.Replace("a + b", "a - b"));

        var result = RunTwice(first, second);

        foreach (var step in Steps)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => Reused.Contains(reason), step);
        }

        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void MovingDeclarations_ChangesTheModelsButNotTheGeneratedFragment()
    {
        // A blank line at the top moves every declaration. The positions are part of the models, so the entity models
        // change. The fragment does not depend on positions when there are no diagnostics, so it is not generated again.
        var (first, second) = Edit(Sources.Invoice, "\n\n" + Sources.Invoice);

        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Entities).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Unchanged);
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingAnEntity_RunsTheEntityStepAndRegeneratesTheFragment()
    {
        // Guid and long have the same length, so the edit moves no later declaration.
        var (first, second) = Edit(Sources.Invoice, Sources.Invoice.Replace("public Guid Id", "public long Id"));

        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Entities).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);

        // The records and the stub are untouched.
        Reasons(result, TrackingNames.Records).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Externals).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingTheNamespace_RunsTheNamespaceStepAndRegeneratesTheFragment()
    {
        var (first, second) = Edit(Sources.Invoice, Sources.Invoice.Replace("CedarNamespace(\"Billing\")", "CedarNamespace(\"Accounting\")"));

        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Namespace).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
    }

    // The same steps and the Actions step, for a source that declares actions. The Invoice source has none, so its Actions
    // step has no output and is not part of Steps.
    private static readonly string[] StepsWithActions = Steps.Concat(new[] { TrackingNames.Actions }).ToArray();

    [Fact]
    public void RunningAgainWithActions_ReusesEveryStep()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.BothActionStyles);
        var result = RunTwice(compilation, compilation);

        foreach (var step in StepsWithActions)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached, step);
        }

        OutputReasons(result).Should().NotBeEmpty();
        OutputReasons(result).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void AddingAnUnrelatedFile_LeavesTheActionsStepAndTheOutputUnchanged()
    {
        var first = GeneratorHarness.CreateCompilation(Sources.Actions);
        var second = first.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public class Unrelated { }", GeneratorHarness.DefaultParseOptions, path: "Unrelated.cs"));
        var result = RunTwice(first, second);

        foreach (var step in StepsWithActions)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => Reused.Contains(reason), step);
        }

        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingAnActionName_RunsTheActionsStepAndRegeneratesTheOutput()
    {
        // Same length, so no later declaration moves.
        var (first, second) = Edit(Sources.Actions, Sources.Actions.Replace("\"readInvoice\"", "\"readInvoicf\""));
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Actions).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);
        // The types are untouched.
        Reasons(result, TrackingNames.Entities).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Records).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Externals).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void MovingActionDeclarations_ChangesTheActionModelsButNotTheGeneratedOutput()
    {
        // The positions are part of the action models but not of the fragment result, so the files are not generated again.
        var (first, second) = Edit(Sources.Actions, "\n\n" + Sources.Actions);
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Actions).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Unchanged);
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingTheResourcesOfAnAction_RunsTheActionsStepAndRegeneratesTheOutput()
    {
        var (first, second) = Edit(Sources.MultiTypeActions, Sources.MultiTypeActions.Replace("typeof(Receipt), typeof(Invoice) })]", "typeof(Receipt), typeof(Report) })]"));
        var result = RunTwice(first, second);
        Reasons(result, TrackingNames.Actions).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Entities).Should().OnlyContain(reason => Reused.Contains(reason));
    }
    [Fact]
    public void AddingWhitespaceInAnArrayOfTypes_DoesNotRegenerateTheOutput()
    {
        var (first, second) = Edit(Sources.MultiTypeActions, Sources.MultiTypeActions.Replace("typeof(Receipt), typeof(Invoice) })]", "typeof(Receipt),   typeof(Invoice) })]"));
        var result = RunTwice(first, second);
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Unchanged);
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }
    [Fact]
    public void ChangingAnEntity_LeavesTheActionsStepUnchanged()
    {
        var (first, second) = Edit(Sources.Actions, Sources.Actions.Replace("Number", "Numbex"));
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Entities).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Actions).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    // The same steps, the Actions step and the Policies step, for a source that declares policies. The Invoice source has none.
    private static readonly string[] StepsWithPolicies = StepsWithActions.Concat(new[] { TrackingNames.Policies }).ToArray();

    // A compilation of several files, and the same compilation after the text of one file was replaced.
    private static (CSharpCompilation Original, CSharpCompilation Edited) EditFile(IReadOnlyList<(string Path, string Text)> files, int index, string edited)
    {
        var first = GeneratorHarness.CreateCompilation(files);
        var tree = CSharpSyntaxTree.ParseText(edited, GeneratorHarness.DefaultParseOptions, path: files[index].Path);
        return (first, first.ReplaceSyntaxTree(first.SyntaxTrees[index], tree));
    }

    private static string FragmentSource(GeneratorRunResult result) =>
        result.GeneratedSources.Single(source => source.HintName == "CedarFragment.g.cs").SourceText.ToString();

    [Fact]
    public void RunningAgainWithPolicies_ReusesEveryStep()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.TypedPolicies);
        var result = RunTwice(compilation, compilation);

        foreach (var step in StepsWithPolicies)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached, step);
        }

        OutputReasons(result).Should().NotBeEmpty();
        OutputReasons(result).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void AddingAnUnrelatedFile_LeavesThePoliciesStepAndTheOutputUnchanged()
    {
        var first = GeneratorHarness.CreateCompilation(Sources.TypedPolicies);
        var second = first.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public class Unrelated { }", GeneratorHarness.DefaultParseOptions, path: "Unrelated.cs"));
        var result = RunTwice(first, second);

        foreach (var step in StepsWithPolicies)
        {
            Reasons(result, step).Should().NotBeEmpty(step);
            Reasons(result, step).Should().OnlyContain(reason => Reused.Contains(reason), step);
        }

        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void EditingAPolicyBody_RunsThePoliciesStepAndRegeneratesTheOutput_ButNotTheTypes()
    {
        // The same length, so no later declaration moves.
        var (first, second) = Edit(Sources.TypedPolicies, Sources.TypedPolicies.Replace("\"approver\"", "\"approvex\""));
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Policies).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);
        FragmentSource(result).Should().Contain("approvex");
        Reasons(result, TrackingNames.Entities).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Records).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Externals).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Actions).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void EditingARawPolicy_RunsThePoliciesStepAndRegeneratesTheOutput()
    {
        var (first, second) = Edit(Sources.RawPolicies, Sources.RawPolicies.Replace("readInvoice", "readInvoicf"));
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Policies).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        FragmentSource(result).Should().Contain("readInvoicf");
        Reasons(result, TrackingNames.Entities).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void MovingPolicyDeclarations_ChangesThePolicyModelsButNotTheGeneratedOutput()
    {
        // The positions are part of the policy models but not of the fragment result, so the files are not generated again.
        var (first, second) = Edit(Sources.TypedPolicies, "\n\n" + Sources.TypedPolicies);
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Policies).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Unchanged);
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingAnEntity_LeavesThePoliciesStepUnchanged()
    {
        var (first, second) = Edit(Sources.TypedPolicies, Sources.TypedPolicies.Replace("Number", "Numbex"));
        var result = RunTwice(first, second);

        Reasons(result, TrackingNames.Entities).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Policies).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    // A policy reads the Cedar namespace and the declarations of other files, so the statement has to follow them. These tests
    // change only the other file. They show what the pipeline does when the policy declaration itself did not change.

    [Fact]
    public void ChangingTheNamespaceInAnotherFile_ChangesTheStatements()
    {
        const string Namespace = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"Billing\")]\n";
        const string Policies = "using Oproto.Cedar;\n[CedarEntity] public class Doc { }\n[CedarActions(Resource = typeof(Doc))] public static class Acts { [CedarAction] public const string Read = \"read\"; }\n"
            + "public static class Policies { [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Doc>()); }\n";
        var files = new[] { ("A.cs", Namespace), ("B.cs", Policies) };
        var (first, second) = EditFile(files, 0, Namespace.Replace("Billing", "Accounting"));
        var result = RunTwice(first, second);

        FragmentSource(result).Should().Contain("Accounting::Action::").And.Contain("Accounting::Doc").And.NotContain("Billing::");
    }

    [Fact]
    public void ChangingTheEnumRepresentationInAnotherFile_ChangesTheStatements()
    {
        const string Enum = "using Oproto.Cedar;\n[CedarEnum(CedarEnumRepresentation.String)] public enum Status { Draft = 1, Paid = 2 }\n";
        const string Policies = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\n[CedarEntity] public class Doc { [CedarAttribute] public Status Status { get; set; } }\n"
            + "public static class Policies { [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Doc>()).When((p, r) => r.Status == Status.Paid); }\n";
        var files = new[] { ("A.cs", Enum), ("B.cs", Policies) };
        var (first, second) = EditFile(files, 0, Enum.Replace("String", "Long"));
        var result = RunTwice(first, second);

        FragmentSource(result).Should().Contain("resource.Status == 2").And.NotContain("\"\"Paid\"\"");
    }

    private static string TypeNamesOf(GeneratorRunResult result) =>
        result.GeneratedSources.Single(source => source.HintName == "CedarTypeNames.g.cs").SourceText.ToString();
    [Fact]
    public void MovingDeclarations_LeavesTheTypeNamesFileReused()
    {
        var (first, second) = Edit(Sources.TypeNamesProject, "\n\n" + Sources.TypeNamesProject);
        var result = RunTwice(first, second);
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => reason == IncrementalStepRunReason.Unchanged);
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
        TypeNamesOf(result).Should().Contain("public const string Invoice");
    }
    [Fact]
    public void AddingAnEntity_RegeneratesTheTypeNamesFile()
    {
        var (first, second) = Edit(Sources.TypeNamesProject, Sources.TypeNamesProject.Replace("[CedarRecord]\n    public class Address", "[CedarEntity] public class Receipt { }\n    [CedarRecord]\n    public class Address"));
        var result = RunTwice(first, second);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);
        TypeNamesOf(result).Should().Contain("public const string Receipt = @\"Billing::Receipt\";");
    }

    // ---- the MSBuild property CedarGeneratedNamespace ----------------------------------------------------------------

    // Runs on one compilation with the first set of build properties, then again with the second set.
    private static GeneratorRunResult RunWithProperties(
        Compilation compilation,
        IReadOnlyDictionary<string, string> first,
        IReadOnlyDictionary<string, string> second)
    {
        var driver = GeneratorHarness.CreateDriver(trackSteps: true, buildProperties: first);
        driver = driver.RunGenerators(compilation);
        driver = driver.WithUpdatedAnalyzerConfigOptions(new BuildPropertiesProvider(second));
        driver = driver.RunGenerators(compilation);
        return driver.GetRunResult().Results[0];
    }

    private static IReadOnlyDictionary<string, string> Props(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value);

    [Fact]
    public void ChangingTheGeneratedNamespaceProperty_RegeneratesTheFragmentAndKeepsTheDeclarationsCached()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.Invoice);

        var result = RunWithProperties(compilation, Props(), Props(("CedarGeneratedNamespace", "Custom.Generated")));

        Reasons(result, TrackingNames.Namespace).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        OutputReasons(result).Should().Contain(IncrementalStepRunReason.Modified);
        Reasons(result, TrackingNames.Entities).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Records).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Externals).Should().OnlyContain(reason => Reused.Contains(reason));
        result.GeneratedSources.Select(source => source.SourceText.ToString())
            .Should().OnlyContain(text => text.Contains("namespace Custom.Generated\n"));
    }

    [Fact]
    public void ChangingTheGeneratedNamespaceProperty_BackToTheDefault_RegeneratesTheFragment()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.Invoice);

        var result = RunWithProperties(compilation, Props(("CedarGeneratedNamespace", "Custom.Generated")), Props());

        Reasons(result, TrackingNames.Fragment).Should().Contain(IncrementalStepRunReason.Modified);
        FragmentSource(result).Should().Contain("namespace GeneratorInput.Cedar.Generated\n");
    }

    [Theory]
    [InlineData("Custom.Generated", "  Custom.Generated  ")]
    [InlineData("", "   ")]
    public void ChangingThePropertyToAnEqualValue_LeavesTheFragmentAndTheOutputsReused(string first, string second)
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.Invoice);

        var result = RunWithProperties(
            compilation,
            Props(("CedarGeneratedNamespace", first)),
            Props(("CedarGeneratedNamespace", second)));

        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => Reused.Contains(reason));
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }

    [Fact]
    public void ChangingAnotherBuildProperty_LeavesTheFragmentAndTheOutputsReused()
    {
        var compilation = GeneratorHarness.CreateCompilation(Sources.Invoice);

        var result = RunWithProperties(compilation, Props(("RootNamespace", "A")), Props(("RootNamespace", "B")));

        Reasons(result, TrackingNames.Namespace).Should().OnlyContain(reason => Reused.Contains(reason));
        Reasons(result, TrackingNames.Fragment).Should().OnlyContain(reason => Reused.Contains(reason));
        OutputReasons(result).Should().OnlyContain(reason => Reused.Contains(reason));
    }
}
