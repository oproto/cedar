---
title: "Library"
category: "merge"
order: 36
keywords: ["Oproto.Cedar.Merge", "CedarMerger", "FragmentSource", "FragmentFolder", "MergeResult", "MergeReport", "MergeOptions", "ITargetProfile", "ProfileLimits", "TargetProfiles", "library", "API"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Library
# Library
`Oproto.Cedar.Merge` holds everything the tool does except reading arguments and writing files. All types are in the namespace `Oproto.Cedar.Merge`. The library is synchronous, works in memory and uses no reflection, so it is AOT and trimmer safe. CI checks this: `tests/aot-smoke` calls `CedarMerger.Merge` in a binary that is published with `PublishAot` and runs it on Linux. The check covers the library only. The `cedar-merge` tool is a regular .NET tool.
| Type | Role |
|------|------|
| `FragmentSource` | The three texts of one project and its name |
| `CedarMerger` | `Merge(sources, options)` returns a `MergeResult` |
| `MergeOptions` | The target profile |
| `MergeResult` | The outputs, the report and the diagnostics |
| `MergeReport`, `MergeReportSource`, `MergeReportCounts` | The report, with `ToJson()` |
| `MergeDiagnostic`, `MergeSeverity`, `MergeCodes` | One finding, its severity and the code constants |
| `FragmentFolder`, `FragmentDiscovery` | Reads the sources of a folder |
| `ITargetProfile`, `ProfileInput`, `ProfileLimits`, `VerifiedPermissionsProfile`, `TargetProfiles` | Target profiles and their limits |
## Merging in memory
```csharp
using Oproto.Cedar.Merge;

var billingSchema = """{ "Billing": { "entityTypes": { "Invoice": { "memberOfTypes": ["Identity::Tenant"] } }, "actions": {} } }""";
var billingExternals = """{ "formatVersion": 1, "assembly": "Billing", "namespace": "Billing", "externalTypes": [{ "name": "Identity::Tenant" }] }""";
var identitySchema = """{ "Identity": { "entityTypes": { "Tenant": { } }, "actions": {} } }""";
var identityExternals = """{ "formatVersion": 1, "assembly": "Identity", "namespace": "Identity", "externalTypes": [] }""";

var sources = new List<FragmentSource>
{
    new FragmentSource("billing", billingSchema, billingExternals, assemblyName: "Billing"),
    new FragmentSource("identity", identitySchema, identityExternals, assemblyName: "Identity"),
};

MergeResult result = CedarMerger.Merge(sources);
if (result.Succeeded)
{
    string schema = result.SchemaJson!;
    Console.WriteLine(schema);
}
```
- `Merge` throws `ArgumentNullException` for a null list and `ArgumentException` for a null source or two sources with the same name. Problems in the fragments are diagnostics, never exceptions.
- `policiesJson` is optional. `assemblyName` is the file stem that the `assembly` member is compared with (`CEDARM101`). Leave it out for a source that has no file.
- The optional display paths `SchemaFile`, `ExternalsFile` and `PoliciesFile` are init properties that only appear in the report.
- The text outputs have **no trailing newline**. Add one `\n` when you write a file, as the tool does.
## Reading the result
```csharp
using Oproto.Cedar.Merge;

static void Print(MergeResult result)
{
    foreach (MergeDiagnostic diagnostic in result.Diagnostics)
    {
        var sources = string.Join(", ", diagnostic.Sources);
        Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message} [{sources}] {diagnostic.Path}");
    }

    MergeReportCounts counts = result.Report.Counts;
    Console.WriteLine($"{counts.EntityTypes} entity types, {counts.Policies} policies, {counts.Errors} errors");

    if (result.Succeeded)
    {
        string schema = result.SchemaJson!;                       // merged schema, pretty
        string manifest = result.PolicyManifestJson!;             // merged policy manifest, pretty
        string putSchema = result.PutSchemaJson()!;               // input for put-schema
        string statements = result.PolicyStatements()!;           // Cedar text for 'cedar validate'
        Console.WriteLine(schema.Length + manifest.Length + putSchema.Length + statements.Length);
    }

    string report = result.Report.ToJson();
    Console.WriteLine(report);
}
```
| Member | Content |
|--------|---------|
| `Succeeded` | `true` when there is no error. Warnings are allowed. |
| `SchemaJson`, `PolicyManifestJson` | The merged outputs, `null` when the merge failed. |
| `PutSchemaJson()` | `{ "cedarJson": "<compact schema>" }`, pretty printed. `null` when the merge failed. |
| `PolicyStatements()` | The statements joined with a blank line. `null` when the merge failed, and an empty string when there are no policies. |
| `Report` | The `MergeReport`: `Profile`, `Succeeded`, `Sources`, `Counts`, `Diagnostics` and `ToJson()`. |
| `Diagnostics` | The diagnostics of the report. Sorted by code, then path, then sources, then message. |
| `WithDiagnostics(...)` | A new result with more diagnostics. An added error drops all outputs. |
`MergeDiagnostic` is a record with `Code`, `Severity`, `Message`, `Sources` and `Path` (a JSON Pointer or `null`). The code strings are constants of `MergeCodes`, for example `MergeCodes.SchemaConflict`. See [Diagnostics](diagnostics.md).
## Reading a folder
`FragmentFolder.Discover` applies the rules of [Inputs and Source Names](inputs.md): recursive search, grouping by stem, source names and exclude globs.
```csharp
using Oproto.Cedar.Merge;

FragmentDiscovery discovery = FragmentFolder.Discover("fragments", exclude: new[] { "**/obj/**" });

// Unpaired files are diagnostics (CEDARM002, CEDARM003), not exceptions.
MergeResult result = CedarMerger.Merge(discovery.Sources);
if (discovery.Diagnostics.Count > 0)
{
    result = result.WithDiagnostics(discovery.Diagnostics);
}

Console.WriteLine(result.Succeeded);
```
- `Discover(root, exclude, nameOverride)` throws `DirectoryNotFoundException` when `root` does not exist, and `IOException` for a file that cannot be read. `nameOverride` sets the name of the single source of the folder, like a `sources` entry of the config.
- Two folders can produce sources with the same name. `CedarMerger.Merge` throws for that, so check the names of the combined list first, as the tool does.
- An unpaired file is not returned as a source. Merge the complete ones and add the discovery diagnostics with `WithDiagnostics`, so the report holds every error.
## Profiles and limits
`MergeOptions.Profile` defaults to `TargetProfiles.VerifiedPermissions()`. Pass limits to change the defaults:
```csharp
using Oproto.Cedar.Merge;

var limits = new ProfileLimits { MaxSchemaBytes = 120000, MaxTemplates = 50 };
var options = new MergeOptions { Profile = TargetProfiles.VerifiedPermissions(limits) };

ITargetProfile? byName = TargetProfiles.Find("verified-permissions", limits);   // null when unknown
Console.WriteLine(string.Join(", ", TargetProfiles.Names));
Console.WriteLine(options.Profile.Name + " " + (byName is not null));
```
`ProfileLimits.Default` has `MaxSchemaBytes` 100000, `MaxNamespaces` 100, `MaxPolicyBytes` 10000, `MaxTemplates` 40 and `MaxPolicyNameLength` 145. `SchemaSizeWarningPercent` is the percentage of `MaxSchemaBytes` from which the profile adds the warning `CEDARM102` (default 80, `0` disables, a value of 100 or more never warns). See [Profiles and Limits](profiles.md).
## A custom target profile
A profile implements `ITargetProfile`. It runs after the merge rules passed and receives the facts of the merged result as a `ProfileInput`: the namespaces with their sources, the compact schema size, the merged policies with kind, size in UTF-8 bytes and sources, and the `namespace` members of the externals files and manifests. No merge code changes when a profile is added.
```csharp
using Oproto.Cedar.Merge;

public sealed class FewPoliciesProfile : ITargetProfile
{
    private readonly int _maxPolicies;

    public FewPoliciesProfile(int maxPolicies) => _maxPolicies = maxPolicies;

    public string Name => "few-policies";

    public IReadOnlyList<MergeDiagnostic> Check(ProfileInput input)
    {
        var diagnostics = new List<MergeDiagnostic>();
        if (input.Policies.Count > _maxPolicies)
        {
            var owners = input.Policies.SelectMany(policy => policy.Sources).Distinct().Order().ToList();
            diagnostics.Add(new MergeDiagnostic(
                "TEAM001",
                MergeSeverity.Error,
                $"There are {input.Policies.Count} policies, above the limit of {_maxPolicies}.",
                owners,
                "/policies"));
        }

        return diagnostics;
    }
}

public static class CustomProfileExample
{
    public static MergeResult Run(IReadOnlyList<FragmentSource> sources) =>
        CedarMerger.Merge(sources, new MergeOptions { Profile = new FewPoliciesProfile(10) });
}
```
Use a code of your own for a custom check. The `CEDARM` prefix belongs to the merge library. `TargetProfiles` lists only the built-in profile, so the tool cannot select a custom one.
