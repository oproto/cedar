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
}
