---
title: "Cedar Schema"
category: "schema"
order: 10
keywords: ["schema", "source generator", "fragment", "CedarFragment", "cedarschema.json", "cedarexternals.json", "build task", "GenerateCedarFragment", "CedarFragmentOutputDirectory"]
---
[Documentation](../README.md) > Cedar Schema
# Cedar Schema
Oproto.Cedar turns attributes on C# types into a Cedar JSON schema fragment at build time. This section documents what exists today: the namespace, entity types, attributes, enums, records and references to types that another project defines. Actions, policies and the merge tool are not implemented. See [Design Decisions](../design/README.md).
## How it works
1. The project references `Oproto.Cedar`. The package ships the attributes, the source generator (as an analyzer) and an MSBuild task. Until a package is published, `examples/Oproto.Cedar.Examples` shows the in-repo wiring: project references plus an import of `Oproto.Cedar/build/Oproto.Cedar.targets`, which stands in for the import that NuGet adds.
2. The code declares a Cedar namespace and marks types and properties. See [Declaring Entities](declaring-entities.md).
3. The generator emits `CedarFragment.g.cs` with the class `Oproto.Cedar.Generated.CedarFragment`. It is `internal static` and has three `const string` members.

| Member | Content |
|--------|---------|
| `Namespace` | The Cedar namespace of the project |
| `SchemaJson` | The Cedar JSON schema fragment |
| `ExternalsJson` | The references to types that other projects define |

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

4. After the compiler has run, the build task `WriteCedarFragmentTask` reads the three constants from the compiled assembly in `obj/` and writes the two output files. The task reads the assembly metadata and loads no code from it. A constant string is safe for AOT and trimming.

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
- Before the compile, and again when the task starts, the build deletes the two files of the project. A failed build, a project that lost its Cedar types or `GenerateCedarFragment=false` therefore leaves no stale file.
- The task fails the build with an `Oproto.Cedar:` error when the assembly declares Cedar types but contains no `CedarFragment`. This happens when a `CEDAR` diagnostic was lowered to a warning or `none`, for example in a `.globalconfig` file or in `NoWarn`.
- The targets are in the package's `build/` folder, not `buildTransitive/`. Only a project with a direct `PackageReference` to `Oproto.Cedar` writes files. A project that gets `Oproto.Cedar` transitively does not.
- Design-time builds of the IDE write nothing, and `dotnet clean` does not remove the files.
- The task adds the written files to the item `@(CedarFragmentFile)`.

## The two output files
| File | Content |
|------|---------|
| `<AssemblyName>.cedarschema.json` | A Cedar JSON schema. `cedar validate --schema-format json` reads it directly. |
| `<AssemblyName>.cedarexternals.json` | The types that this project references and does not define. See [External References](external-references.md). |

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

`commonTypes` is present only when the project declares a record type. `actions` is always an empty object, because actions are not implemented. A Cedar namespace object must contain `actions`.

## Validating the output
`tests/fixtures/cedar/validate.sh` builds the example, reads the files that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar`, merges the generated schema with hand-written schemas of the other owners and runs `cedar validate` with the Cedar CLI. CI runs it in the `cedar-validation` job. Amazon Verified Permissions has not been used to check the output.

## Pages
- [Declaring Entities](declaring-entities.md): namespace, entities, attributes, enums, records and `From`
- [Type Mapping](type-mapping.md): which .NET types map to which Cedar types
- [External References](external-references.md): `MemberOf`, stubs and the externals file
- [Diagnostics](diagnostics.md): `CEDAR001` to `CEDAR007`
