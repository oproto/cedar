---
title: "Design Decisions"
category: "reference"
order: 80
keywords: ["design", "decisions", "schema", "namespace", "memberOf", "external references", "merge"]
---
[Documentation](../README.md) > Design Decisions
# Design Decisions
Working record of the design discussion. The schema side of the "Decided" items is implemented (see the table below). Actions, policies, the merge tool, target profiles and the "Open" items are not. Names in the unimplemented sketches are illustrative and may change. The [API Draft](api-draft.md) sketches the code for actions and policies. The implemented API is documented in [Cedar Schema](../schema/README.md).
## Context
Several repositories each emit partial Cedar schema fragments and policy bundles at build time through a source generator. A merge tool in CI/CD combines the fragments from all repositories and validates the result. The primary target is Amazon Verified Permissions.
## Implementation status
| Decided item | Status |
|---|---|
| Entities declared with attributes, opt-in per property | Implemented. See [Declaring Entities](../schema/declaring-entities.md). |
| `memberOf` on the child only | Implemented. |
| Explicit namespace | Implemented (`CEDAR001`). |
| References: type reference, stub, string | Implemented for `MemberOf`. Entity-valued attributes take a type reference only. See [External References](../schema/external-references.md). |
| Stub with a shape | Implemented. The merge tool check is not. |
| Referenced libraries are references only | Not implemented: Cedar attributes of referenced assemblies are not read. A stub is the way to name such a type. |
| Actions with a constant each | Not implemented. |
| Policies, raw and typed | Not implemented. |
| Output: Cedar JSON schema | Implemented as two files, see below. Policy manifest not implemented. |
| An MSBuild task writes the files after the build | Implemented in `Oproto.Cedar.Build`, bundled in `Oproto.Cedar`. See [Cedar Schema](../schema/README.md#where-the-files-are-written). |
| Merge rules | Not implemented. |
| Type mapping | Implemented, see [Type Mapping](../schema/type-mapping.md). `TimeOnly` and `Dictionary` are not mapped. |
| Target profiles | Not implemented. |
| Enums need an explicit representation | Implemented (`CEDAR003`). |
## Decided
### Schema entities are declared with attributes, opt-in per property
A class is a Cedar entity when it carries an entity attribute. Only properties marked with an attribute attribute are exported. A class can be a domain model or a separate schema class. A separate schema class can optionally link to a model, so the generator can check at compile time that the linked properties still exist with the same types.
```csharp skip
[CedarEntity(MemberOf = typeof(Tenant))]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; }
    public string CustomerTaxId { get; set; }   // not marked, not exported
}
```
### `memberOf` is declared on the child only
This matches Cedar's `memberOfTypes`. A parent type knows nothing about its children. The parent type does not have to exist as a C# type in the project.
### The namespace must be declared explicitly
Each project declares its Cedar namespace with an assembly-level attribute. The generator reports an error when a project declares Cedar types and no namespace. It does not fall back to the C# namespace or to an empty namespace.
Verified Permissions requires non-empty schema keys, so an empty namespace is not valid for it. Verified Permissions supports multiple namespaces per schema, with a default quota of 100. The value is the library user's choice. A system can use one namespace shared by all projects, or a namespace per service. The library supports both and does not recommend one. The namespace is part of every type name used in policies and in request entity data, so changing it later is a breaking change.
### References to types defined elsewhere
Three forms are supported:
- A **type reference** to a local entity or to an external stub class.
- An **external stub**, an empty marker class that names a type defined in another project. The generator emits a reference, not a definition. The merge tool checks that exactly one fragment defines the type.
- A **string** with the fully qualified name, as an escape hatch.
```csharp skip
[CedarExternal("MyApp::Tenant")]
public sealed class TenantRef;

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice { }
```
The same forms apply to entity-valued attributes and to the principal and resource types of an action.

A stub can declare a shape: properties on the stub class, marked with the same opt-in attribute as any entity. The properties describe what this repository relies on. They are checked locally, for example when the generator checks a policy, and the merge tool verifies each one against the owner's definition (name, type and whether it is required). A stub with properties is still a reference, not a definition, so it never conflicts with the owner, and different repositories can stub different subsets of the same type.
### Referenced libraries are references only
A stub emits a reference, never a definition. A library made only of stubs contributes nothing to the output schema.
A project can also reference a library that contains real definitions, for example a shared library that depends on the project where `Tenant` is defined. The source generator can read the Cedar attributes in referenced assemblies, so the project sees the real definition. The rule is the same as for stubs: the referencing project reads those types for local validation and emits only references to them. The definition belongs to the build of the project that owns it. Because the real definition is visible, a stub does not need to declare a shape for such a type.
A project does not re-emit definitions it does not own. Two alternatives were considered and dropped until there is a use case: re-emitting every visible definition, and shipping a fragment inside a library's package for transitive collection.

### Actions are declared flexibly, and every action gets a constant
The declaration style is not fixed (for example a static class of constants, an enum or an attribute). Whatever the style, the generator emits a constant for each action so code can reference it.
### Policies are available as raw Cedar text and as a typed form
Raw text is the escape hatch. The typed form is translated to Cedar text by the source generator at compile time, from the syntax tree and semantic model of restricted lambda or builder expressions. Dynamic expressions would use raw text.
### Output
- Schema fragments use the Cedar JSON schema format, which Verified Permissions accepts natively as `cedarJson`.
- Policies are Cedar text statements, bundled in one JSON manifest with IDs and descriptions.
- The human-readable `.cedarschema` form can be derived later with the Cedar CLI.
- An MSBuild task writes the files after every build, as in the open-api project. The source generator cannot write files. The details of the task are under Proposed.
### Merge rules
- The same type defined identically in two fragments is allowed and de-duplicated.
- The same type defined differently is an error that names both source repositories.
- There is no silent union.
### Type mapping
The target is Cedar 4 only. Verified Permissions disabled the authorization APIs for Cedar 2 policy stores in April 2026.

| .NET | Cedar | Notes |
|---|---|---|
| `string`, `Guid`, `char` | `String` | |
| `Ulid` (`Ulid` or `System.Ulid`) | `String` | Matched by type name, so the generator has no package dependency on a Ulid library. |
| `bool` | `Boolean` | |
| `int`, `long`, `short`, `byte`, `uint` | `Long` | |
| `ulong` | error | It can overflow `Long`. |
| `float`, `double` | error | Cedar has no floating point. |
| `decimal` | `decimal` | Cedar keeps at most 4 fractional digits. The limit is documented, not enforced. |
| `DateTime`, `DateTimeOffset` | `datetime` | Millisecond precision. |
| `DateOnly` | `datetime` | Cedar accepts a date-only `datetime` value. |
| `TimeSpan` | `duration` | |
| `IPAddress` | `ipaddr` | |
| `IEnumerable<T>`, arrays, `HashSet<T>` | `Set<T>` | |
| enum | `String` or `Long` | The representation must be declared. |
| property typed as a `[CedarEntity]` class | `Entity` reference | A reference, not a nested record. |
| nested class | `Record` | Inline, or a named common type when marked as a record type. Both are supported. An inline class needs at least one marked property, see below. |

- A nullable property, or a nullable reference type, is an optional attribute (`required: false`). An explicit override is available.
- A property can name its Cedar type explicitly, for custom value objects that are a string or a long in Cedar.

### Target profiles
Rules that depend on the target are grouped in a profile. The first profile is Verified Permissions. The merge tool and the generator check against a profile through one abstraction, so adding a profile (for example plain Cedar) does not require changing the checks themselves.

The Verified Permissions profile reports an error for:
- an empty namespace or empty schema key
- a merged schema above 100,000 bytes
- more than 100 namespaces
- a policy above 10,000 bytes
- more than 40 policy templates
- a policy template whose principal or resource is unconstrained

The size and count limits are configurable, because several of these quotas can be raised on request. The transitive parent limit of 100 depends on runtime data, so only a warning about deep hierarchies is possible.

### Enums need an explicit representation
An enum property must say whether it is represented as a string or a long. A missing choice is a diagnostic.
### A type without Cedar properties is an error unless it is a record type
A class or struct of the project that is used as an attribute type and has no marked property is a diagnostic, not a silent empty record. An intentionally empty record is declared with the record attribute. An explicit type on the property also skips the check.
## Open
- **`decimal` precision.** The current rule accepts `decimal` and documents the 4-digit limit. Whether the lossy case needs an explicit marker is to be confirmed.
- **`TimeOnly`.** Not mapped for now. `duration` since midnight is a possible mapping.
- **`Dictionary<string, T>`.** Unsupported for now. Cedar entity tags are a string-keyed map with one value type, and could back this later.
- **Action hierarchies.** Deferred. Action groups could later be declared on the child with a member-of declaration, as for entities, so nothing decided now blocks them.
- **Policy names and templates.** See the proposal below.

## Proposed
Choices that the design left open. The first slice implements the smallest option for each one. They are not decided. A rename or a different choice is a change in one place. The attribute names and the diagnostic IDs are placeholders.
### Output and attributes
| # | Open point | Choice in the first slice |
|---|---|---|
| 1 | How the generator hands the fragment to build and CI | One class per project, `Oproto.Cedar.Generated.CedarFragment` (`internal static`, `const string Namespace`, `SchemaJson`, `ExternalsJson`), in `CedarFragment.g.cs`. A generator cannot write files, so the build task reads the three constants and writes the files (rows 20 to 27). |
| 2 | Fragment file names and layout | Two files per project: `<AssemblyName>.cedarschema.json` (pure Cedar JSON schema) and `<AssemblyName>.cedarexternals.json`. The Cedar CLI rejects unknown keys, so the references cannot be inside the schema. Pretty-printed with 2 spaces, `\n` line breaks, sorted keys. The task adds one trailing `\n`. |
| 3 | `MemberOf` string form | Fully qualified and used as written: at least two segments separated by `::`, each matching `[A-Za-z_][A-Za-z0-9_]*`. Anything else is `CEDAR005`. |
| 4 | Shape of the externals file | `{"namespace": ..., "externalTypes": [{"name": ..., "attributes"?: {...}}]}`. One entry per stub plus one per distinct `MemberOf` string that no stub names. Sorted by name. |
| 5 | `decimal` marker | None. `decimal` maps to the `decimal` extension type and the 4-digit limit is documented, not enforced. |
| 6 | Attribute and diagnostic names | `CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarExternal` and `CedarRecord`. Diagnostics `CEDAR001` to `CEDAR007`. |
| 7 | `MemberOf` property type | `object? MemberOf` on `CedarEntity`. It accepts `typeof(X)` or a string. One parent only. |
| 8 | Type and presence overrides | `CedarAttribute.Type` (`CedarType`) and `CedarAttribute.Presence` (`CedarPresence`), both with an `Inferred` default. `CedarAttribute.Name` is a `string?`. |
| 9 | Types that can be referenced | Only types of the current compilation are local entities, records and stubs. A Cedar type of a referenced assembly is `CEDAR005` as `MemberOf` and `CEDAR002` as an attribute type. `[CedarEnum]` is read from any assembly. |
| 10 | Exported properties | Properties declared on the class itself, instance, with `[CedarAttribute]`. The Cedar name is the C# property name unchanged. |
| 11 | Collections | Arrays and any `IEnumerable<T>` (`List<T>`, `HashSet<T>`, `IReadOnlyList<T>`) map to `Set<T>`. `string` is not a collection. Dictionaries are `CEDAR002`. |
| 12 | Types outside the table | `sbyte`, `ushort`, `nint`, `object`, `TimeOnly`, dictionaries and classes of other assemblies are `CEDAR002`. |
| 13 | Entity and record names | The C# simple name. There is no `Name` property on `CedarEntity` or `CedarRecord`. References use the qualified name (`Billing::Tenant`). |
| 14 | Duplicate attribute names in one type | `CEDAR006`, with the word "attribute" in the message. |
| 15 | Explicit empty namespace | `[assembly: CedarNamespace("")]` is accepted and passed through. Profile checks are not implemented. |
| 16 | Output when there are errors | Any error emits no `CedarFragment`. A project with no Cedar type emits nothing. A project with only stubs and a namespace emits a fragment with empty `entityTypes`. |
| 17 | Common type reference form | `{"type": "Billing::Address"}` and `{"type": "Entity", "name": "Billing::Customer"}`. Validated with Cedar CLI 4.15.0, not with Amazon Verified Permissions. |
| 18 | Cedar CLI check in CI | The fragment is deep-merged with `jq` with hand-written schemas of the owners (`tests/fixtures/cedar`) and validated against a policy. Two negative checks must fail: the fragment without the owner schema (exit 1) and an invalid policy (exit 3). |
| 19 | Type without Cedar properties | `CEDAR007`, "Attribute type has no Cedar properties", an error on the property. Not raised for a type with `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]`, or when `Type =` is set. Properties inherited from a base class do not count. The ID and the wording are placeholders. |
| 20 | Where the task ships | Bundled in the `Oproto.Cedar` package: `build/Oproto.Cedar.targets` and `build/Oproto.Cedar.Build.dll`. `Oproto.Cedar.Build` is not packable and the package has no dependency on it. One `PackageReference` gives a consumer the task. |
| 21 | Property names and defaults | `GenerateCedarFragment` (default `true`, `false` opts out) and `CedarFragmentOutputDirectory` (default `$(BaseOutputPath)cedar`, so `bin/cedar/`, relative paths resolve against the project directory). `CedarBuildTaskAssembly` overrides the task dll and is used only by the in-repo example. The task fills the item `@(CedarFragmentFile)`. The default does not depend on configuration, so CI finds the files without knowing it. |
| 22 | How the task gets the JSON | It reads the `const string` fields of `Oproto.Cedar.Generated.CedarFragment` from the intermediate assembly in `obj/` with `System.Reflection.Metadata`. It loads no type and runs no user code, and needs no `EmitCompilerGeneratedFiles` setting. The package does not ship `System.Reflection.Metadata.dll`. |
| 23 | Copy next to the assembly | None. Only the dedicated folder is written, so publish and pack file rules are not affected. |
| 24 | Multi-targeting | With `TargetFrameworks`, the output goes to a `$(TargetFramework)` subfolder (`bin/cedar/net10.0/`). Inner builds can run in parallel and `#if` can make the fragments differ. |
| 25 | Stale files | The two files of the project are deleted before `CoreCompile` and again when the task starts. A failed compile, a project that lost its Cedar types or `GenerateCedarFragment=false` leaves no file. The files are not in `FileWrites`, so `dotnet clean` keeps them. Design-time builds write nothing. |
| 26 | Task error guard | A `CEDAR` error fails `CoreCompile`, so the write target does not run. When a diagnostic is lowered to a warning or `none` (a `.globalconfig` file or `NoWarn`; a section-scoped `.editorconfig` does not lower a generator diagnostic in this SDK), the task fails with an `Oproto.Cedar:` error if the assembly has types with a Cedar attribute and no `CedarFragment`. A project with no Cedar types is a quiet no-op. Task errors have no diagnostic ID. An unreadable assembly or a file that cannot be written is also an error. |
| 27 | Direct reference only, test project | The targets are in `build/`, not `buildTransitive/`, so only a project with a direct reference writes files. The integration test project is `Oproto.Cedar.IntegrationTests`, so the CI loop (`*Tests.csproj`) runs it. It builds sample projects offline against the local package with an isolated packages folder. |
### Details the first slice fixed
- All seven diagnostics are errors, and any error suppresses `CedarFragment.g.cs`.
- `CEDAR002` also covers a cycle between `[CedarRecord]` types (Cedar 4.15.0 rejects it) and mapping that nests deeper than 32 levels.
- The element nullability of a set is ignored (`List<int?>` is `Set<Long>`). A type that implements `IEnumerable<T>` for more than one `T` is `CEDAR002`.
- `Type =` replaces the whole inferred type, including a collection. Presence still follows nullability unless `Presence =` is set.
- A type with several Cedar attributes is resolved as entity, then stub, then record.
- Stub names are used as written and are not validated. They take part in `CEDAR006`.
- `CEDAR006`: the first declaration by file path and position is the original, and every later one is reported. Entities, records and stubs collide by qualified name. Attribute duplicates are checked per type.
- Static properties and indexers are never exported, even when marked. Records and structs can be entities. A positional record parameter needs `[property: CedarAttribute]`.
- `[assembly: CedarNamespace(null)]` or a non-string argument counts as a missing namespace. `MemberOf = null` counts as not set. `MemberOf` with a number, an array or another constant is `CEDAR005`.
- `CEDAR004` matches the model property by C# property name, on the type or a base type, with any accessibility. Reference-type nullable annotations are ignored, so `string` and `string?` match, but `int` and `int?` do not.
- A plain class of another assembly is `CEDAR002`.
- Entity and record names use the simple name of nested types, so `A.Item` and `B.Item` collide.
- Namespace and attribute names are passed through as written, with JSON and C# escaping. A namespace may contain `::`.
- The analyzer release files list the IDs in `AnalyzerReleases.Unshipped.md`. `AnalyzerReleases.Shipped.md` has only the header, because nothing is shipped yet.
- The example fixture schema of the owner (`identity.cedarschema.json`) also declares `Identity::User` as a member of `Identity::Tenant`, so the policy resolves `principal is Identity::User`.
- `tests/fixtures/cedar/validate.sh` exits 2 when a tool is missing and 1 when a check fails. It recreates `artifacts/cedar` on each run.
- The task writes each constant plus one `\n`, as UTF-8 without a byte order mark. The generated constants have no trailing newline. The example `Program.cs` only prints the schema.
- The task reads `Namespace`, `SchemaJson` and `ExternalsJson`, but only an empty or missing `SchemaJson` or `ExternalsJson` is an error.
- `tests/fixtures/cedar/validate.sh` deletes `examples/Oproto.Cedar.Examples/bin/cedar` before the build and exits 1 when the build did not write both files.
## Proposed: policy names and templates
Not decided. Recorded for the discussion.

- Verified Permissions generates policy IDs on creation, so a later deploy step cannot match a policy in the store to a policy in code unless the code gives it a stable identity.
- Every policy requires an explicit name in code. The name is emitted in the policy manifest. A name collision across repositories is an error, as for types.
- Whether the name is also embedded in the policy text as a Cedar annotation depends on whether Verified Permissions accepts annotations in static policies. This has not been verified. A fallback is carrying the name in the policy description.
- A policy template is emitted as template text with `?principal` and `?resource` placeholders. Creating policies linked to a template at runtime is out of scope. The Verified Permissions default is 40 templates per policy store.
