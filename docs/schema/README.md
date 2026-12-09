---
title: "Cedar Schema"
category: "schema"
order: 10
keywords: ["schema", "source generator", "fragment", "CedarFragment", "CedarTypeNames", "cedarschema.json", "cedarexternals.json", "cedarpolicies.json", "PoliciesJson", "build task", "GenerateCedarFragment", "CedarFragmentOutputDirectory"]
---
[Documentation](../README.md) > Cedar Schema
# Cedar Schema
Oproto.Cedar turns attributes on C# types into a Cedar JSON schema fragment at build time. This section documents the schema side: the namespace, entity types, attributes, enums, records and references to types that another project defines, and the files that the build writes. Actions and policies have their own section, [Actions and Policies](../policies/README.md). The files are the input of the [merge tool](../merge/README.md). See [Design Decisions](../design/README.md).
## How it works
1. The project references `Oproto.Cedar`. The package ships the attributes, the source generator (as an analyzer) and an MSBuild task. Until a package is published, `examples/Oproto.Cedar.Examples` shows the in-repo wiring: project references plus an import of `Oproto.Cedar/build/Oproto.Cedar.targets`, which stands in for the import that NuGet adds.
2. The code declares a Cedar namespace and marks types and properties. See [Declaring Entities](declaring-entities.md).
3. The generator emits `CedarFragment.g.cs` with the class `Oproto.Cedar.Generated.CedarFragment`. It is `internal static` and has three `const string` members, and a fourth one when the project declares policies.

| Member | Content |
|--------|---------|
| `Namespace` | The Cedar namespace of the project |
| `SchemaJson` | The Cedar JSON schema fragment |
| `ExternalsJson` | The references to types that other projects define |
| `PoliciesJson` | The policy manifest. Present only when the project declares at least one policy. See [Actions and Policies](../policies/README.md#the-policy-manifest). |

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

   The generator also emits `CedarTypeNames.g.cs` with `Oproto.Cedar.Generated.CedarTypeNames`, an `internal static class` of `const string` members with the qualified Cedar names of the types, so code does not repeat them as string literals. See [Generated type names](declaring-entities.md#generated-type-names).
4. After the compiler has run, the build task `WriteCedarFragmentTask` reads the constants from the compiled assembly in `obj/` and writes the output files. The task reads the assembly metadata and loads no code from it. A constant string is safe for AOT and trimming.

Both strings use `\n` line breaks and 2-space indentation and have no trailing newline. The task appends one `\n` and writes UTF-8 without a byte order mark.

If the generator reports an error, the compile fails and the task does not run. A project that declares no Cedar type emits nothing, reports nothing and writes no files.

## Where the files are written

The files appear in `bin/cedar/` of the project after every build, whatever the configuration. Two MSBuild properties change this:

```xml
<PropertyGroup>
  <!-- Default: true. Set to false to write no files. -->
  <GenerateCedarFragment>false</GenerateCedarFragment>
  <!-- Default: $(BaseOutputPath)cedar, that is bin/cedar. A relative path is relative to the project directory. -->
  <CedarFragmentOutputDirectory>$(MSBuildProjectDirectory)/artifacts/cedar</CedarFragmentOutputDirectory>
</PropertyGroup>
```

- When the project sets `TargetFrameworks`, each target framework writes to its own subfolder, for example `bin/cedar/net10.0/`. The fragments of two frameworks can differ, and the inner builds can run in parallel.
- Before the compile, and again when the task starts, the build deletes the files of the project. A failed build or a project that lost its Cedar types therefore leaves no stale file. With `GenerateCedarFragment=false` the targets do not run at all, so they neither write nor delete: files of an earlier build stay as they are.
- The task fails the build with an `Oproto.Cedar:` error when the assembly declares Cedar types but contains no `CedarFragment`. This happens when a `CEDAR` diagnostic was lowered to a warning or `none`, for example in a `.globalconfig` file or in `NoWarn`.
- The targets are in the package's `build/` folder, not `buildTransitive/`. Only a project with a direct `PackageReference` to `Oproto.Cedar` writes files. A project that gets `Oproto.Cedar` transitively does not.
- Design-time builds of the IDE write nothing, and `dotnet clean` does not remove the files.
- The task adds the written files to the item `@(CedarFragmentFile)`.

## The output files
| File | Content |
|------|---------|
| `<AssemblyName>.cedarschema.json` | A Cedar JSON schema. `cedar validate --schema-format json` reads it directly. |
| `<AssemblyName>.cedarexternals.json` | The types that this project references and does not define. See [External References](external-references.md). |
| `<AssemblyName>.cedarpolicies.json` | The policies of the project, as a manifest. Written only when the project declares policies. See [Actions and Policies](../policies/README.md). |

The Cedar CLI rejects unknown keys in a schema, so the references cannot live inside the schema file.

The schema has this layout. Keys are sorted ordinally, so the output is stable and diff-friendly.

```json
{
  "Billing": {
    "commonTypes": { },
    "entityTypes": { },
    "actions": { }
  }
}
```

`commonTypes` is present only when the project declares a record type. `actions` has one entry per declared action, see [Actions](../policies/actions.md), and is an empty object when the project declares none. A Cedar namespace object must contain `actions`.

## Validating the output
The [merge tool](../merge/README.md) combines the fragments of several projects and can run `cedar validate` on the result. `tests/fixtures/cedar/validate.sh` builds the example, merges its generated files with the hand-written fragment of the owner of the identity types using `cedar-merge merge --cedar-validate`, and checks the generated policies against the merged schema. CI runs it in the `cedar-validation` job. One manual run of the merged example output against Amazon Verified Permissions was accepted, see [Verify with Verified Permissions](../merge/verify-with-verified-permissions.md).

## Pages
- [Declaring Entities](declaring-entities.md): namespace, entities, attributes, enums, records and `From`
- [Type Mapping](type-mapping.md): which .NET types map to which Cedar types
- [External References](external-references.md): `MemberOf`, stubs and the externals file
- [Diagnostics](diagnostics.md): `CEDAR001` to `CEDAR013`
- [Actions and Policies](../policies/README.md): actions, raw and typed policies and the policy manifest
- [Merge Tool](../merge/README.md): combining the fragments of several projects
