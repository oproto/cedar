using Oproto.Cedar.AotSmoke;
using Oproto.Cedar.AotSmoke.Cedar.Generated;
using Oproto.Cedar.Merge;
// Native AOT smoke test. It runs the generated fragment and the merge library inside a published native binary,
// and exits with a non-zero code when a check fails. See tests/aot-smoke/README.md.
var failures = new List<string>();
void Check(bool condition, string description)
{
    if (!condition)
    {
        failures.Add(description);
    }
}
try
{
    // 1. The generator output: the constants exist in the binary and are not empty.
    Check(CedarFragment.Namespace == "Smoke", "CedarFragment.Namespace is 'Smoke'");
    Check(CedarFragment.SchemaJson.Contains("\"readDocument\"", StringComparison.Ordinal), "the schema has the action readDocument");
    Check(CedarFragment.SchemaJson.Contains("\"Document\"", StringComparison.Ordinal), "the schema has the entity Document");
    Check(CedarFragment.ExternalsJson.Contains("Identity::Tenant", StringComparison.Ordinal), "the externals name Identity::Tenant");
    Check(CedarFragment.PoliciesJson.Contains("readers-read-published-documents", StringComparison.Ordinal), "the manifest has the typed policy");
    Check(CedarActionNames.DocumentActions.Read == "readDocument", "CedarActionNames.DocumentActions.Read is 'readDocument'");
    // 2. The merge: the owner defines Identity::Tenant and Identity::User, the smoke fragment refers to them through stubs.
    const string identitySchema = """
        {
          "Identity": {
            "entityTypes": {
              "Tenant": { "shape": { "type": "Record", "attributes": { "Plan": { "type": "String" } } } },
              "User": { "shape": { "type": "Record", "attributes": { "Department": { "type": "String" } } } }
            },
            "actions": {}
          }
        }
        """;
    const string identityExternals = """{ "formatVersion": 1, "assembly": "Identity", "namespace": "Identity", "externalTypes": [] }""";
    var sources = new[]
    {
        new FragmentSource("identity", identitySchema, identityExternals),
        new FragmentSource("smoke", CedarFragment.SchemaJson, CedarFragment.ExternalsJson, CedarFragment.PoliciesJson),
    };
    MergeResult result = CedarMerger.Merge(sources);
    Check(result.Succeeded, "the merge succeeded: " + string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
    var schema = result.SchemaJson ?? "";
    Check(schema.Contains("\"Identity\"", StringComparison.Ordinal) && schema.Contains("\"Smoke\"", StringComparison.Ordinal), "the merged schema has both namespaces");
    Check(!schema.Contains("failed to resolve", StringComparison.Ordinal), "the merged schema has no unresolved reference");
    Check((result.PolicyManifestJson ?? "").Contains("readers-read-published-documents", StringComparison.Ordinal), "the merged manifest has the policy");
    Check((result.PutSchemaJson() ?? "").Contains("cedarJson", StringComparison.Ordinal), "the put-schema document has a cedarJson member");
    // 3. A failing merge reports a diagnostic and does not throw: the stub refers to a type that nobody defines.
    MergeResult unresolved = CedarMerger.Merge([new FragmentSource("smoke", CedarFragment.SchemaJson, CedarFragment.ExternalsJson, CedarFragment.PoliciesJson)]);
    Check(!unresolved.Succeeded && unresolved.Diagnostics.Any(d => d.Code == "CEDARM022" || d.Code == "CEDARM020"), "a missing owner is reported as a diagnostic");
}
catch (Exception ex)
{
    failures.Add("unexpected exception: " + ex);
}
if (failures.Count > 0)
{
    foreach (var failure in failures)
    {
        Console.Error.WriteLine("FAIL: " + failure);
    }
    return 1;
}
Console.WriteLine("AOT smoke test PASS: generated fragment and merge ran as a native binary");
return 0;
