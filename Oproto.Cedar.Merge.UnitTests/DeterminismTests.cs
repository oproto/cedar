using System.Text;
using System.Text.Json;

namespace Oproto.Cedar.Merge.UnitTests;

public class DeterminismTests
{
    [Fact]
    public void SourceOrderDoesNotChangeAnyOutput()
    {
        var sources = Fixture.Load();
        var expected = Snapshot(CedarMerger.Merge(sources));

        foreach (var permutation in new[] { new[] { 1, 0 }, new[] { 0, 1 } })
        {
            var shuffled = permutation.Select(i => sources[i]).ToList();

            Snapshot(CedarMerger.Merge(shuffled)).Should().Be(expected);
        }
    }

    [Fact]
    public void KeyOrderOfTheInputDoesNotChangeAnyOutput()
    {
        var sources = Fixture.Load();
        var expected = Snapshot(CedarMerger.Merge(sources));
        var reversed = sources.Select(s => new FragmentSource(
            s.Name,
            Reverse(s.SchemaJson),
            Reverse(s.ExternalsJson),
            s.PoliciesJson == null ? null : Reverse(s.PoliciesJson),
            s.AssemblyName)
        {
            SchemaFile = s.SchemaFile,
            ExternalsFile = s.ExternalsFile,
            PoliciesFile = s.PoliciesFile,
        }).ToList();

        Snapshot(CedarMerger.Merge(reversed)).Should().Be(expected);
    }

    [Fact]
    public void DiagnosticsDoNotDependOnSourceOrder()
    {
        string Schema(string entity) => "{\"Billing\":{\"entityTypes\":{\"" + entity + "\":{\"memberOfTypes\":[\"Missing::T\"]}},\"actions\":{}}}";
        var a = new FragmentSource("a", Schema("One"), Frag.Externals("Billing", "a"));
        var b = new FragmentSource("b", Schema("Two"), Frag.Externals("Billing", "b"));

        var first = CedarMerger.Merge(new[] { a, b }).Report.ToJson();
        var second = CedarMerger.Merge(new[] { b, a }).Report.ToJson();

        second.Should().Be(first);
    }

    [Fact]
    public void RunningTwiceGivesTheSameText()
    {
        var sources = Fixture.Load();

        Snapshot(CedarMerger.Merge(sources)).Should().Be(Snapshot(CedarMerger.Merge(sources)));
    }

    private static string Snapshot(MergeResult result) =>
        string.Join("\n=====\n", result.SchemaJson, result.PolicyManifestJson, result.PutSchemaJson(), result.PolicyStatements(), result.Report.ToJson());

    // Rewrites JSON with the members of every object in reverse order.
    private static string Reverse(string json)
    {
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteReversed(document.RootElement, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteReversed(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().Reverse())
                {
                    writer.WritePropertyName(property.Name);
                    WriteReversed(property.Value, writer);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteReversed(item, writer);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
