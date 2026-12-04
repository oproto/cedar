---
title: "Design Decisions"
category: "reference"
order: 80
keywords: ["design", "decisions", "schema", "namespace", "memberOf", "external references", "merge"]
---
[Documentation](../README.md) > Design Decisions
# Design Decisions
Working record of the design discussion. The schema side, actions and policies of the "Decided" items are implemented (see the table below). The merge library and the `cedar-merge` tool (merge rules, the stub shape check and the Verified Permissions profile) are implemented too, see [Merge Tool](../merge/README.md). The CDK construct, the Lambda function and the "Open" items are not. Names in the unimplemented sketches are illustrative and may change. The [API Draft](api-draft.md) keeps the first sketch of the code for actions and policies next to what was built. The implemented API is documented in [Cedar Schema](../schema/README.md) and [Actions and Policies](../policies/README.md).
## Context
Several repositories each emit partial Cedar schema fragments and policy bundles at build time through a source generator. A merge tool in CI/CD combines the fragments from all repositories and validates the result. The primary target is Amazon Verified Permissions.
## Implementation status
| Decided item | Status |
|---|---|
| Entities declared with attributes, opt-in per property | Implemented. See [Declaring Entities](../schema/declaring-entities.md). |
| `memberOf` on the child only | Implemented. |
| Explicit namespace | Implemented (`CEDAR001`). |
| References: type reference, stub, string | Implemented for `MemberOf`. Entity-valued attributes take a type reference only. See [External References](../schema/external-references.md). |
| Stub with a shape | Implemented, including the merge check against the owner's definition (`CEDARM021`). See [Merge Rules](../merge/merge-rules.md#stubs). |
| Referenced libraries are references only | Not implemented for types: Cedar attributes on the types of referenced assemblies (`[CedarEntity]`, `[CedarRecord]`, `[CedarExternal]`) are not read. A stub is the way to name such a type. The `[CedarAttribute]` properties of base classes of referenced assemblies are read, see the next item. |
| Actions with a constant each | Implemented, in two declaration styles. See [Actions](../policies/actions.md). |
| Policies, raw and typed | Implemented. See [Policies](../policies/policies.md). |
| Output: Cedar JSON schema, policy manifest | Implemented as three files, see below. |
| An MSBuild task writes the files after the build | Implemented in `Oproto.Cedar.Build`, bundled in `Oproto.Cedar`. See [Cedar Schema](../schema/README.md#where-the-files-are-written). |
| Merge rules | Implemented in `Oproto.Cedar.Merge` and the `cedar-merge` tool. See [Merge Rules](../merge/merge-rules.md). |
| Type mapping | Implemented, see [Type Mapping](../schema/type-mapping.md). `TimeOnly` and `Dictionary` are not mapped. |
| Target profiles | Implemented for Verified Permissions, with configurable limits and the policy name check (`CEDARM035`). The check for a template with an unconstrained principal or resource is not implemented, because it needs a Cedar parser. See [Profiles and Limits](../merge/profiles.md). |
| Enums need an explicit representation | Implemented (`CEDAR003`). |
| Base classes are flattened into records and entities | Implemented, also for base classes of referenced assemblies (`CEDAR013` for a base that cannot be read). See [Declaring Entities](../schema/declaring-entities.md#base-classes) and the [token claims recipe](../policies/actions.md#recipe-access-token-claims-as-shared-context). |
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
- An **external stub**, an empty marker class that names a type defined in another project. The generator emits a reference, not a definition. The merge tool checks that a fragment defines the type (`CEDARM020`) and that two fragments do not define it differently (`CEDARM010`).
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
The declaration style is not fixed. Two styles exist (a `const string` field and an enum member, rows 28 to 29 below), and others can follow. Whatever the style, the generator emits a constant for each action so code can reference it.
### Policies are available as raw Cedar text and as a typed form
Raw text is the escape hatch. The typed form is translated to Cedar text by the source generator at compile time, from the syntax tree and semantic model of restricted builder expressions. Dynamic expressions use raw text. The built shapes are under Proposed (rows 34 to 43).
### Output
- Schema fragments use the Cedar JSON schema format, which Verified Permissions accepts natively as `cedarJson`.
- Policies are Cedar text statements, bundled in one JSON manifest with names and descriptions.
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
Rules that depend on the target are grouped in a profile. The first profile is Verified Permissions. The merge library checks against a profile through one abstraction (`ITargetProfile`), so adding a profile (for example plain Cedar) does not require changing the checks themselves.

The Verified Permissions profile reports an error for:
- an empty namespace or empty schema key
- a merged schema above 100,000 bytes
- more than 100 namespaces
- a policy above 10,000 bytes
- more than 40 policy templates
- a policy template whose principal or resource is unconstrained (not implemented: it needs a Cedar parser, so it is left to the Cedar CLI and Verified Permissions)

The size and count limits are configurable, because several of these quotas can be raised on request. The transitive parent limit of 100 depends on runtime data, so only a warning about deep hierarchies is possible.

### Enums need an explicit representation
An enum property must say whether it is represented as a string or a long. A missing choice is a diagnostic.
### A type without Cedar properties is an error unless it is a record type
A class or struct of the project that is used as an attribute type and has no marked property is a diagnostic, not a silent empty record. An intentionally empty record is declared with the record attribute. An explicit type on the property also skips the check.
### Base classes are flattened into records and entities
Cedar has no built-in context fields and no record inheritance. The only stock convention is in Verified Permissions: with `IsAuthorizedWithToken`, the claims of an access token are mapped to the context and read as `context.token.<claim>`, and the schema must declare them. An application also wants to share its own context fields across actions. The generator therefore flattens: the `[CedarAttribute]` properties of the base classes of a `[CedarRecord]` or `[CedarEntity]` type become attributes of its record or entity shape. The base class needs no Cedar attribute, so a plain abstract class works as a shared base. A base that is a record or an entity itself still emits its own definition. The output is the same text as the same shape declared directly on the type. Oproto.Cedar ships no stock token or claim types: an application declares the shape that it relies on (see the [recipe](../policies/actions.md#recipe-access-token-claims-as-shared-context)). This replaces the first-slice rule that only properties declared on the class itself are exported.
A base class can also be declared in a referenced assembly, for example a shared contracts library that references `Oproto.Cedar` and defines a `CallerContext` for every service. The generator reads its `[CedarAttribute]` properties from the metadata symbols and flattens them like those of a base class of the project. This is consistent with "Referenced libraries are references only": flattening copies the properties into a type that the project owns and emits, and nothing that another project owns is re-emitted or referenced. The properties of a library base class must not need a definition of the library: scalars, collections of them, nullable forms and enums (the `[CedarEnum]` representation is read from any assembly). A property typed as a record, entity or stub of another assembly is an error for now, because reading such types from referenced assemblies is deferred (see the next section and rows 56 to 62).
## Open
- **`decimal` precision.** The current rule accepts `decimal` and documents the 4-digit limit. Whether the lossy case needs an explicit marker is to be confirmed.
- **`TimeOnly`.** Not mapped for now. `duration` since midnight is a possible mapping.
- **`Dictionary<string, T>`.** Unsupported for now. Cedar entity tags are a string-keyed map with one value type, and could back this later.
- **Action hierarchies.** Deferred. Action groups could later be declared on the child with a member-of declaration, as for entities, so nothing decided now blocks them.
- **Verified Permissions acceptance.** Whether Amazon Verified Permissions accepts annotations in static policies is not verified. The generator writes none. Empty `appliesTo` arrays are confirmed: the probe of row 100 was accepted by `put-schema` on 2026-12-04. See the end of the Proposed section.

## Proposed
Choices that the design left open. The first and the third slice implement the smallest option for each one. They are not decided. A rename or a different choice is a change in one place. The attribute names and the diagnostic IDs are placeholders.
### Output and attributes
| # | Open point | Choice in the first slice |
|---|---|---|
| 1 | How the generator hands the fragment to build and CI | One class per project, `Oproto.Cedar.Generated.CedarFragment` (`internal static`, `const string Namespace`, `SchemaJson`, `ExternalsJson`, and `PoliciesJson` when the project has policies, row 45), in `CedarFragment.g.cs`. A generator cannot write files, so the build task reads the constants and writes the files (rows 20 to 27 and 44 to 46). |
| 2 | Fragment file names and layout | Two files per project: `<AssemblyName>.cedarschema.json` (pure Cedar JSON schema) and `<AssemblyName>.cedarexternals.json`. The Cedar CLI rejects unknown keys, so the references cannot be inside the schema. Pretty-printed with 2 spaces, `\n` line breaks, sorted keys. The task adds one trailing `\n`. |
| 3 | `MemberOf` string form | Fully qualified and used as written: at least two segments separated by `::`, each matching `[A-Za-z_][A-Za-z0-9_]*`. Anything else is `CEDAR005`. |
| 4 | Shape of the externals file | `{"formatVersion": 1, "assembly": ..., "namespace": ..., "externalTypes": [{"name": ..., "attributes"?: {...}}]}` (the first two members were added with the merge tool, row 63). One entry per stub plus one per distinct `MemberOf` string that no stub names. Sorted by name. |
| 5 | `decimal` marker | None. `decimal` maps to the `decimal` extension type and the 4-digit limit is documented, not enforced. |
| 6 | Attribute and diagnostic names | `CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarExternal` and `CedarRecord`. Diagnostics `CEDAR001` to `CEDAR007`. |
| 7 | `MemberOf` property type | `object? MemberOf` on `CedarEntity`. It accepts `typeof(X)` or a string. One parent only. |
| 8 | Type and presence overrides | `CedarAttribute.Type` (`CedarType`) and `CedarAttribute.Presence` (`CedarPresence`), both with an `Inferred` default. `CedarAttribute.Name` is a `string?`. |
| 9 | Types that can be referenced | Only types of the current compilation are local entities, records and stubs. A Cedar type of a referenced assembly is `CEDAR005` as `MemberOf` and `CEDAR002` as an attribute type. `[CedarEnum]` is read from any assembly. |
| 10 | Exported properties | Instance properties with `[CedarAttribute]` that the type declares or inherits from a base class, of the project or of a referenced assembly (fourth and fifth slice, rows 49 to 62). The Cedar name is the C# property name unchanged. |
| 11 | Collections | Arrays and any `IEnumerable<T>` (`List<T>`, `HashSet<T>`, `IReadOnlyList<T>`) map to `Set<T>`. `string` is not a collection. Dictionaries are `CEDAR002`. |
| 12 | Types outside the table | `sbyte`, `ushort`, `nint`, `object`, `TimeOnly`, dictionaries and classes of other assemblies are `CEDAR002`. |
| 13 | Entity and record names | The C# simple name. There is no `Name` property on `CedarEntity` or `CedarRecord`. References use the qualified name (`Billing::Tenant`). |
| 14 | Duplicate attribute names in one type | `CEDAR006`, with the word "attribute" in the message. |
| 15 | Explicit empty namespace | `[assembly: CedarNamespace("")]` is accepted and passed through. The Verified Permissions profile of the merge tool reports it as `CEDARM030`. |
| 16 | Output when there are errors | Any error emits no `CedarFragment`. A project with no Cedar type emits nothing. A project with only stubs and a namespace emits a fragment with empty `entityTypes`. |
| 17 | Common type reference form | `{"type": "Billing::Address"}` and `{"type": "Entity", "name": "Billing::Customer"}`. Validated with Cedar CLI 4.15.0, not with Amazon Verified Permissions. |
| 18 | Cedar CLI check in CI | The fragments are merged with `cedar-merge` with the hand-written fragment of the owner (`tests/fixtures/cedar/identity`) and the merged policies are validated against the merged schema (`--cedar-validate`). Three negative checks must fail: the fragment without the owner schema (exit 1), an invalid policy (exit 3) and a schema without the actions (exit 3). Row 48 describes the third slice. |
| 19 | Type without Cedar properties | `CEDAR007`, "Attribute type has no Cedar properties", an error on the property. Not raised for a type with `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]`, or when `Type =` is set. A type whose only marked properties are inherited is not empty. The ID and the wording are placeholders. |
| 20 | Where the task ships | Bundled in the `Oproto.Cedar` package: `build/Oproto.Cedar.targets` and `build/Oproto.Cedar.Build.dll`. `Oproto.Cedar.Build` is not packable and the package has no dependency on it. One `PackageReference` gives a consumer the task. |
| 21 | Property names and defaults | `GenerateCedarFragment` (default `true`, `false` opts out) and `CedarFragmentOutputDirectory` (default `$(BaseOutputPath)cedar`, so `bin/cedar/`, relative paths resolve against the project directory). `CedarBuildTaskAssembly` overrides the task dll and is used only by the in-repo example. The task fills the item `@(CedarFragmentFile)`. The default does not depend on configuration, so CI finds the files without knowing it. |
| 22 | How the task gets the JSON | It reads the `const string` fields of `Oproto.Cedar.Generated.CedarFragment` from the intermediate assembly in `obj/` with `System.Reflection.Metadata`. It loads no type and runs no user code, and needs no `EmitCompilerGeneratedFiles` setting. The package does not ship `System.Reflection.Metadata.dll`. |
| 23 | Copy next to the assembly | None. Only the dedicated folder is written, so publish and pack file rules are not affected. |
| 24 | Multi-targeting | With `TargetFrameworks`, the output goes to a `$(TargetFramework)` subfolder (`bin/cedar/net10.0/`). Inner builds can run in parallel and `#if` can make the fragments differ. |
| 25 | Stale files | The files of the project are deleted before `CoreCompile` and again when the task starts. A failed compile or a project that lost its Cedar types leaves no file. With `GenerateCedarFragment=false` the targets do not run, so they write and delete nothing and files of an earlier build stay. The files are not in `FileWrites`, so `dotnet clean` keeps them. Design-time builds write nothing. |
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
- Static properties and indexers are never exported, even when marked. (The fourth slice changed which instance properties count: see rows 49 to 55.) Records and structs can be entities. A positional record parameter needs `[property: CedarAttribute]`.
- `[assembly: CedarNamespace(null)]` or a non-string argument counts as a missing namespace. `MemberOf = null` counts as not set. `MemberOf` with a number, an array or another constant is `CEDAR005`.
- `CEDAR004` matches the model property by C# property name, on the type or a base type, with any accessibility. Reference-type nullable annotations are ignored, so `string` and `string?` match, but `int` and `int?` do not.
- A plain class of another assembly is `CEDAR002`.
- Entity and record names use the simple name of nested types, so `A.Item` and `B.Item` collide.
- Namespace and attribute names are passed through as written, with JSON and C# escaping. A namespace may contain `::`.
- The analyzer release files list the IDs in `AnalyzerReleases.Unshipped.md`. `AnalyzerReleases.Shipped.md` has only the header, because nothing is shipped yet.
- The example fixture schema of the owner (`identity.cedarschema.json`) declares `Identity::User` as a member of `Identity::Tenant` and `Identity::Group`, with the attributes `Department` and `Roles`, so the generated policies resolve `principal is Identity::User in Identity::Group::"finance"`.
- `tests/fixtures/cedar/validate.sh` exits 2 when a tool is missing and 1 when a check fails. It recreates `artifacts/cedar` on each run.
- The task writes each constant plus one `\n`, as UTF-8 without a byte order mark. The generated constants have no trailing newline. The example `Program.cs` only prints the schema.
- The task reads `Namespace`, `SchemaJson` and `ExternalsJson`, but only an empty or missing `SchemaJson` or `ExternalsJson` is an error.
- `tests/fixtures/cedar/validate.sh` deletes `examples/Oproto.Cedar.Examples/bin/cedar` before the build and exits 1 when the build did not write the schema, the externals file or the policy manifest.
### Actions and policies (third slice)
Rows 28 to 48 are the smallest option for each open point of the third slice. They are not decided. Attribute names, builder type names and diagnostic IDs are placeholders that live in one place: the library types and `Oproto.Cedar.SourceGenerator/Model/CedarNames.cs`.

| # | Open point | Choice in the third slice |
|---|---|---|
| 28 | Action declaration styles | Two styles, one rule: an action is a **field that carries `[CedarAction]` inside a type that carries `[CedarActions]`**. Constants: a `const string` field in a class or struct, and the value is the Cedar action name. Enum: a member of an enum, and the member name is the Cedar action name. Deferred: an attribute on a method or property, string literals in a policy, a name taken from a naming convention, action groups. A `[CedarAction]` field outside a `[CedarActions]` type is ignored, and a policy that references it gets `CEDAR012`. |
| 29 | Constant for every action | The generator emits `CedarActionNames.g.cs`: `internal static class Oproto.Cedar.Generated.CedarActionNames` with one nested `internal static class` per `[CedarActions]` type and one `public const string` per action, for both styles. Same-project typed policies reference the declared constant or enum member, because the generator cannot see generated code. Two `[CedarActions]` types with one simple name are `CEDAR006` ("Action container name"). Emitted only when there is at least one action and no error. |
| 30 | Attribute and type names | `CedarActionsAttribute` (class, struct, enum; `Principal`, `Resource`, `Context` as defaults), `CedarActionAttribute` (field; same three properties override), `CedarPolicyAttribute` (field, property, method; `Name`, `Description`). Builder types in `Oproto.Cedar`: `Policy` (abstract; `Permit`, `Forbid`, `Entity<T>`, `Has<T>`), `Policy<TPrincipal, TResource>` (`When`, `Unless`), `EntityScope`, `ActionScope`, `ScopeClause<T>`, `ActionClause`, `EntityRef<T>`. The builder types are in `Oproto.Cedar`, so no new package. |
| 31 | Action context | `Context = typeof(X)` where `X` is a `[CedarRecord]` of the project. Written as `"context": {"type": "<ns>::X"}`. No `Context` means no `context` key. |
| 32 | Missing `Principal` or `Resource` | Nothing errors. The schema always writes `"appliesTo": {"principalTypes": [...], "resourceTypes": [...]}`, with an empty array for a missing side. The Cedar CLI rejects a missing key and accepts an empty array. Verified Permissions accepts it: the probe of row 100 was put to the real service on 2026-12-04 (`put-schema` accepted both probe actions). |
| 33 | `appliesTo` and context type check | Principal and resource are a `[CedarEntity]` or `[CedarExternal]` type of this project, written qualified (entity) or as declared (stub). The context is a `[CedarRecord]` of this project. Anything else is `CEDAR008`. |
| 34 | Policy member shapes | Raw: a `const string` field. Typed: a `static` property (expression body or initializer) or a `static` non-generic parameterless method with an expression body, typed `Policy` or `Policy<,>`. Anything else is `CEDAR009`. The name is `Name` or the member name. `Description` goes to the manifest. |
| 35 | Typed form signature | `Policy.Permit` and `Policy.Forbid` take the three scope lambdas (principal, action, resource), all required. `TPrincipal` and `TResource` are inferred from the lambda results, so `r.Status` is typed. Scopes: `Any()`, `Is<T>()`, `In(EntityRef)`, `IsIn<T, TParent>(EntityRef)`, `Equals(EntityRef)`; action `Any()`, `Equals(string)`, `Equals(Enum)`. `When`, `Unless`, `When<TContext>` and `Unless<TContext>` each write one clause in call order. `Policy.Entity<T>("id")` names an entity and `Policy.Has(r.Attr)` checks an optional attribute. `action in` is deferred. |
| 36 | Typed expression set | Operands: attribute paths from a condition parameter through `[CedarAttribute]` properties that the receiver's type declares or inherits from a base class (of the project or of a referenced assembly), the parameters, constants of type string, bool, an integer type or an enum, and `Policy.Entity<T>("id")`. Operators: `==` and `!=` on one kind (string, bool, long, enum, entity), `<`, `<=`, `>`, `>=` on `Long`, `&&`, `||`, `!`, a bare boolean attribute, `set.Contains(x)` and `Policy.Has(path)`. Parentheses only where Cedar needs them. Decimal, datetime, duration, ipaddr, string methods, arithmetic, local variables, other method calls and block bodies are `CEDAR009` and point to raw text. |
| 37 | Enum values | `[CedarEnum(String)]`: the member name as a Cedar string. `[CedarEnum(Long)]`: the integer value. An enum without `[CedarEnum]` is `CEDAR009`. |
| 38 | Attribute names in expressions | The name of the `[CedarAttribute]` property (`Name` or the C# name), written `.name`. A name that is not `[A-Za-z_][A-Za-z0-9_]*`, or is `true false if then else in is like has`, is written `["name"]` and `has "name"`. Only types of this project expose attributes. |
| 39 | Context in conditions | `c.Attr` is allowed only when the action scope is `Equals(<declared action>)`, that action has a `Context` (its own or the container default), and the `TContext` of `When<TContext>` is that type. Otherwise `CEDAR010`. |
| 40 | Diagnostic IDs (all errors) | `CEDAR008` action declaration. `CEDAR009` policy declaration or expression (the message ends with the hint to use raw text, except for an empty `Name`). `CEDAR010` attribute not available. `CEDAR011` type is not an entity or stub. `CEDAR012` action not declared. Duplicates reuse `CEDAR006` with the kinds "Policy name", "Action name" and "Action container name". A typed policy reports its first problem only. |
| 41 | Policy names | Ordinal comparison within a project. The first declaration by file path and position is the original. Policy names and action names are separate name spaces from type names. Across projects: the later merge tool. |
| 42 | Raw text checks | The constant must be non-empty and not whitespace (`CEDAR009`). Line endings are normalized to `\n`, and the text is otherwise unchanged. The Cedar CLI in CI is the validator. |
| 43 | Templates | A raw policy whose text contains `?principal` or `?resource` is `"kind": "template"`, else `"static"`. The typed form never produces a template. A match inside a string literal or a comment counts. |
| 44 | Manifest file and layout | `<AssemblyName>.cedarpolicies.json`, pretty-printed like the other files: `{"formatVersion": 1, "assembly", "namespace", "policies": [{"name", "kind", "description"?, "statement"}]}`, sorted by name (ordinal). No annotation, no `@id`, in any statement. |
| 45 | Hand-off to the build task | A fourth constant `CedarFragment.PoliciesJson`, written only when the project has at least one policy. The three other constants are unchanged, so a project without policies has the output of the second slice. The task writes the policies file only when the constant exists, and a present but empty value is an error. |
| 46 | Task and targets | The rules of the second slice: `GenerateCedarFragment`, `CedarFragmentOutputDirectory`, subfolders, stale file deletion (the targets and the task delete the policies file too), quiet no-op. `CedarActionsAttribute` and `CedarPolicyAttribute` count as Cedar types for the "no CedarFragment" guard. `@(CedarFragmentFile)` includes the policies file. |
| 47 | Errors suppress everything | Any `CEDAR` error suppresses `CedarFragment.g.cs` and `CedarActionNames.g.cs`. A project with only actions or policies needs `[assembly: CedarNamespace]` (`CEDAR001`) and emits a schema with empty `entityTypes`. |
| 48 | CI fixtures | The generated policies and actions replace `policies.cedar` and `billing-actions.cedarschema.json`, which are removed. Kept: `identity.cedarschema.json` (with `Group`, the `User` attributes and `memberOfTypes`) and `policies-invalid.cedar` (negative check). New negative check: the generated policies against a schema with `Billing.actions` emptied. |

### Details the third slice fixed
Actions:
- An action name is any non-empty string. A whitespace-only value is a valid name, because Cedar allows any string. Names are escaped in the schema and written as verbatim literals in `CedarActionNames.g.cs`.
- A bad default on `[CedarActions]` is reported once per container, on the attribute argument, with the container name in the message. A bad member value is reported on the member's attribute argument, and a bad field on the field identifier. An action that inherits a bad default gets no extra diagnostic.
- `Principal = null` or a `typeof` that does not resolve counts as not declared, and the container default applies. A type that is both entity and stub resolves as the entity.
- A `[CedarActions]` type without a `[CedarAction]` member still counts as a declaration. It needs `[assembly: CedarNamespace]` and emits a schema with empty `actions` and no `CedarActionNames.g.cs`. `CEDAR001` is reported on the first of all Cedar types, action containers and policies by file path and position.
- `CedarActionNames`: containers and members are sorted by name (ordinal), a C# keyword gets an `@` prefix, and the XML documentation comments hold only identifiers. A container named `CedarActionNames` would not compile and is not guarded.
- The action models carry no location, so moving a declaration does not regenerate the output.

Builder types:
- `Policy<TPrincipal, TResource>` is sealed, and the other builder types have internal constructors. `Policy.Has<T>(T)` is generic, so it works on any attribute type. `EntityRef<T>.Id` is public. All builder methods are inert.
- `When<TContext>` needs the type argument written, because it cannot be inferred from the lambda parameter.

Policies:
- A getter body, a block-bodied method, a field of type `Policy`, a `static readonly string` and an instance member are `CEDAR009`. A raw policy is a `const string` field only. The chain must start with `Policy.Permit` or `Policy.Forbid` followed by direct `.When` and `.Unless` calls. A scope lambda is one call on its own parameter, and the three scope arguments may be positional or named in any order.
- `Name = ""` is `CEDAR009` on the argument. `Name = null` falls back to the member name. `Description` is written whenever it is not null, and it is not validated. A `[CedarPolicy]` on an enum member is ignored, and every declarator of a `const` with several declarators is a policy.
- Layout of the Cedar text: `permit (` or `forbid (`, the principal, action and resource lines indented by four spaces and separated by `,`, `)`, then one `when { expr }` or `unless { expr }` line per call, then `;`. No trailing newline. With an empty namespace the action type is `Action::"name"`.
- `==` and `!=` need two operands of one kind. Sets, records and the context parameter itself are `CEDAR009`. Relation operands are parenthesized, `!` applies to a parenthesized `has`, same-operator nesting is flattened, and an `||` inside `&&` gets parentheses.
- Constants are whatever the compiler folds. `string` and `char` become Cedar strings, and `bool`, the integer types and `ulong` up to `long.MaxValue` become `Long`. `null`, `decimal`, `double`, `float`, `DateTime` and other constants are `CEDAR009`. A non-constant static field is `CEDAR009`.
- An enum member is written with its name or its value. A cast such as `(Color)1` matches the first member with that value, and a value without a member or a `[Flags]` combination is `CEDAR009`. An enum of another assembly works when it has `[CedarEnum]`.
- `Policy.Has(path)` is written with the last attribute only (`resource.Ship has City`). `Contains` needs a set attribute and an argument of the element kind (string, long, boolean or entity). Which `Contains` method the compiler binds does not matter, and an array needs `using System.Linq;`.
- Attribute paths use only `[CedarAttribute]` properties that the receiver's type declares or inherits from a base class of the project (fourth slice). A `Type =` override is honoured: `decimal`, `datetime`, `duration` and `ipaddr` are `CEDAR009` with the extension name. An attribute whose type has no Cedar mapping is `CEDAR010` next to the `CEDAR002` on its declaration. Members of a primitive, set or extension value are `CEDAR009`.
- The context is read through the action's own `Context`, else the container default. A condition with three parameters that never reads `c` is fine.
- Locations: member-shape and empty-text problems on the member identifier, `CEDAR011` on the type argument, `CEDAR012` on the argument expression, `CEDAR010` on the member access and `CEDAR009` on the offending sub-expression. The order inside a policy is the principal scope, the action scope, the resource scope, then the conditions in call order.
- When the compiler cannot resolve a call because an argument has an error, the translator picks the single candidate with the written number of type arguments, so the policy reports `CEDAR010` or `CEDAR009` next to the compiler error.
- Not supported in the typed form, all `CEDAR009`: `?.`, `!` (null-forgiving), casts of non-constants, `?:`, `is` patterns, arithmetic on non-constants, lambdas inside conditions, method calls other than `Contains`, `Policy.Has` and `Policy.Entity`, the `.Value` of a nullable struct record and a non-constant entity ID. A project that needs one of these writes raw text.
- Raw template detection is a case-sensitive ordinal search over the whole text, comments and string literals included. Raw text keeps leading and trailing whitespace. Only CRLF and a lone CR become `\n`.
- The manifest is sorted ordinally, so `finance-can-read-invoices` sorts after the upper-case names. Policy names are a separate name space from types and actions.
- A lone surrogate in a string constant and five or more consecutive `!` are not guarded. The Cedar CLI rejects them.

Output and task:
- `GenerateCedarFragment=false` keeps the behavior of the second slice: the targets do not run, so no file is written and stale files of an earlier build stay. Deleting them would change the behavior for all three files.
- A present but empty `PoliciesJson` is reported with the other empty-value errors before any file is written. The policies file is logged only when written.
- The analysis runs inside the `ForAttributeWithMetadataName` transforms. When only another file changes (the namespace, or the representation of an enum), the policy transform runs again and the text follows. An IDE may keep stale policy text until the next full build. This was not tested in an IDE host.

Example, fixtures and documentation:
- `examples/Oproto.Cedar.Examples/Billing.cs` is one file, so the golden test links it. `Golden/example.*` hold its expected schema, externals, manifest and action constants. `Sources.Invoice` is the example without actions and policies.
- `validate.sh` checks the generated manifest with `jq` (the five names, one template, no `@`, every statement names `Billing::Action`), joins the statements with `jq -r '[.policies[].statement] | join("\n\n")'`, and merges only the schema and the identity fixture.
- Negative check 3 names `readInvoice`. The action that the Cedar CLI reports first is not fixed, so the check looks for that name in the output, and the run reported it.
- `docs/policies/policies.md` shows raw text before the typed form. The order is a presentation choice and can change.

### Base classes (fourth slice)
Rows 49 to 55 are the smallest option for each open point of the base class slice. They are not decided.
| # | Open point | Choice in the fourth slice |
|---|---|---|
| 49 | Which properties are exported | Marked instance properties declared on the type or on any base class up to `object`, in the project or (fifth slice) in a referenced assembly. Static properties and indexers still never count. Accessibility is not checked, as before, so a marked private property of a base class is exported too. |
| 50 | Which types flatten | `[CedarRecord]` types (action contexts included), `[CedarEntity]` types, and plain classes that become inline records. Stubs (`[CedarExternal]`) are unchanged: only their own properties count. A type that is both entity and stub flattens as the entity and does not as the stub. Interfaces are not flattened. |
| 51 | Overrides and hiding | An `override` counts once, together with the property that it overrides. The marked member that is closest to the derived type decides the name and the options, so a mark on the base property alone is enough. A property that hides another (`new`) is a different member: both count, and the same name is `CEDAR006`. An unmarked hiding property does not remove the marked base property. |
| 52 | Duplicate attribute names | `CEDAR006`, the existing ID, with the word "attribute" in the message. Base properties are read first, then the derived ones, so the derived property is reported, with the base class named in the message. |
| 53 | Base classes that cannot be read | New `CEDAR013`, "Base class cannot be read", an error on the derived type, for three cases: a generic base class that has marked properties (the type parameters would need substitution), a base class that does not resolve, and (fifth slice, row 57) a marked property of a base class of another assembly whose type is a record, entity or stub of another assembly. A base class of a referenced assembly with scalar, collection or enum properties is read (row 56). A base class without marked properties is silent, whatever its assembly or generic shape. A stub never reports it. |
| 54 | Typed policies | An inherited attribute of an entity, an action context or an inline record is readable exactly like a declared one. `CEDAR010` no longer says that inherited properties are not exported. A property inherited from a base class of another assembly is readable the same way (row 56). When the base cannot be read (a generic base), the property is `CEDAR010` with the reason that the base classes cannot be read, next to the `CEDAR013` on the type. |
| 55 | Output and incrementality | The attributes of a type are sorted by name when written, as before, so the flattened output equals the same shape declared directly. Editing a base class in another file changes the model of every derived type and regenerates the output. |
### Base classes of referenced assemblies (fifth slice)
The decision (base classes from a library are flattened, record, entity and stub types of libraries stay deferred) was made with the user. Rows 56 to 62 are the smallest option for each open point and are not decided.
| # | Open point | Choice in the fifth slice |
|---|---|---|
| 56 | What is read | For every base class in the chain, whatever its assembly, the marked instance properties that the compilation sees, with the `Name`, `Type` and `Presence` options, through overrides, with the same order and duplicate rules as for a base class of the project. Only `public` and `protected` members are imported from a referenced assembly by the compiler, so a marked `private` or `internal` property of a library base is not read (a project base still exports private properties, row 49). |
| 57 | Property types of a library base | Anything that needs no definition: scalars, collections of them, nullable forms and enums. A type that is a `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]` type of another assembly, or another class of another assembly that has marked properties, is `CEDAR013` on the derived type, with a message that says reading record, entity and stub types from referenced assemblies is deferred. `CEDAR013` is reused because it already means "a base class cannot be read", and the existing `CEDAR002` text says "not in the table". An explicit `Type` on the library property avoids the mapping and is accepted. A class of another assembly without marked properties (for example `Uri`) stays `CEDAR002`. |
| 58 | Where a library problem is reported | A property of a referenced assembly has no source position, so `CEDAR002`, `CEDAR003`, `CEDAR004` and `CEDAR006` that concern it are reported on the derived type. A duplicate name is still reported on the derived property when that one is the second occurrence. |
| 59 | Optional properties | The nullable annotation is read from the metadata of the library. A library compiled with nullable reference types disabled has no annotated `string?`, so its reference-type properties are required. `Presence` and `int?` do not depend on that. This is documented, not diagnosed. |
| 60 | Generic and unresolved library bases | As for a base of the project: a generic base class with marked properties and a base that does not resolve (for example a missing reference of the library) are `CEDAR013`. A base without marked properties stays silent. |
| 61 | The library's own namespace | A library that declares only base classes needs no `[CedarNamespace]`: the generator reports `CEDAR001` only for a project that declares Cedar types, actions or policies. A library with Cedar types needs one. The namespace of a library is never read by a consuming project. |
| 62 | Incrementality | Roslyn gives the generator a new compilation when a reference changes, and the type models are value-equatable, so a changed library property regenerates the derived types, and an identical library leaves the output reused. A `GeneratorDriver` test swaps the reference. |
### Merge tool (sixth slice)
The merge library and the tool implement the smallest option for each point below. They are not decided. A rename or a different choice is a change in one place. Rows 63 to 83.
| # | Question | Choice |
|---|----------|--------|
| 63 | Format of the generated files | The externals file and the policy manifest get two new first members, `"formatVersion": 1` (a JSON integer) and `"assembly": "<compilation assembly name>"` (`""` when the compilation has none), then the existing `namespace` and the list. The schema file is unchanged. No package version in any file. The merge accepts `formatVersion` only as the number token `1`. |
| 64 | Public API shape of `Oproto.Cedar.Merge` | Synchronous and in memory: `CedarMerger.Merge(IReadOnlyList<FragmentSource>, MergeOptions?)` returns a `MergeResult`. `FragmentFolder.Discover(root, exclude, nameOverride)` reads folders. Profiles through `ITargetProfile`, `ProfileLimits` and `TargetProfiles`. Problems in fragments are diagnostics, never exceptions. A duplicate source name is an `ArgumentException`. The library has no `await` and no reflection serializer (own JSON tree and writer). See [Library](../merge/library.md). |
| 65 | Config file schema and option names | The command is `cedar-merge merge`. Options: `-i|--input`, `-c|--config`, `--exclude`, `--profile`, `--output-dir`, `--schema-out`, `--policies-out`, `--report-out`, `--put-schema-out`, `--max-schema-bytes`, `--max-namespaces`, `--max-policy-bytes`, `--max-templates`, `--cedar-validate`, `--cedar-path`. The config is strict JSON with the keys `profile`, `inputs`, `sources`, `exclude`, `output`, `limits` and `cedar`. An unknown key is exit 2. The parser is hand written because a parser built on `System.CommandLine` exits with 1 on a parse error and the tool needs 2. `--cedar-validate` can only switch validation on. |
| 66 | Report schema, diagnostic IDs and wording | `{formatVersion, profile, succeeded, sources[{name, assembly, schemaFile, externalsFile, policiesFile}], counts{...}, diagnostics[{code, severity, message, sources, path}]}`, with no timestamp, version or absolute path. IDs `CEDARM001` to `CEDARM005`, `010`, `011`, `020` to `022`, `030` to `034`, `040` and the warning `101`. `path` is a JSON Pointer. Diagnostics sort by code, path, sources and message, all ordinal, so warnings are not sorted last. Item counts and `schemaBytes` are computed only when the stages before the profile passed, so an earlier failure reports 0. See [Diagnostics](../merge/diagnostics.md). |
| 67 | Profile name and the unconstrained-template check | The profile is `verified-permissions` (`TargetProfiles.Names`). The check for a template whose principal or resource is unconstrained is not implemented: it needs a Cedar parser, and the merge reads no policy text. It is left to the Cedar CLI and Verified Permissions. |
| 68 | Structural equality | Objects are equal when they have the same keys with equal values, in any key order. Arrays compare in order. Strings, booleans and numbers (raw text) compare by value. Names are not normalised, so `Tenant` and `Billing::Tenant` differ. |
| 69 | The 100000-byte measure | The compact UTF-8 size of the merged schema: keys sorted, no whitespace, not the pretty file and not the put-schema wrapper. A comparison is strictly greater than, so exactly the limit passes. Which measure Verified Permissions uses has not been verified. |
| 70 | Duplicate source names | Two sources with one name after naming are a usage error (exit 2), and the tool lists all duplicates. Two stems in one folder give two sources with the same name, so they are a duplicate too. A file reached twice (same full path) is used once, and the config source gives the name. |
| 71 | Unknown, extra and unpaired files | Files that do not end in `.cedarschema.json`, `.cedarexternals.json` or `.cedarpolicies.json` are ignored without a warning. A schema without externals is `CEDARM002`, an externals or policies file without a schema is `CEDARM003`, and the incomplete source is not merged. The tool still merges the complete sources so the report holds every error. Exclude runs before pairing. |
| 72 | Source naming and glob | The name is the folder of the files relative to the input root with `/`, or the stem for files in the root, or the config `name`. Sources are processed in ordinal order of name. A glob is split on `/`. A segment that is exactly `**` matches zero or more segments, `*` and `?` stay in one segment, matching is case-sensitive and uses the path relative to the input root, so `*.json` matches only the root. |
| 73 | A namespace in several sources | Allowed. The sections are merged item by item. A namespace value or a section that is not an object is `CEDARM005`. Any member of a namespace that is an object counts as a section, known or not. |
| 74 | Merged policy manifest layout | `{"formatVersion": 1, "policies": [{"name", "kind", "description"?, "statement", "sources"}]}`, sorted by name, with sorted `sources`. No `namespace` and no `assembly` member. Identical policies of several sources collapse, and differing ones are `CEDARM011`. |
| 75 | Stage gating | Load, combine, resolve references, check stubs, merge policies, check the profile. A stage with errors stops the later ones, and all errors of that stage are reported. The profile check runs only after the other stages passed. Warnings never stop anything. The Cedar CLI runs only after a successful merge. |
| 76 | Reference resolution | A name with `::` splits at the last `::`. A name without it is local to the namespace of the reference, with no fallback to the empty namespace. `memberOfTypes`, action principal and resource types and `Entity` must be entity types. `EntityOrCommon` and a bare type name may be common or entity types. Action `memberOf` is not checked. A conflicted item keeps its first definition. |
| 77 | Stub attribute check scope | A stub name must be a qualified entity type of the combined schema (`CEDARM020`). A declared attribute is compared with the owner's inline `Record` shape: it must exist, its type object without `required` must be structurally equal, and the effective `required` (absent means true) must be equal (`CEDARM021`). A shape that is not an inline record counts as "attribute missing". A stub name without `::` is looked up in the empty namespace. |
| 78 | Exit-code split | 0 success (warnings allowed). 1 errors of the merge, reported in the report: load, conflict, unresolved, limit, Cedar validation. 2 usage or I/O error. No arguments or no command prints the help and exits 0. A first argument other than `merge`, `--help`, `-h` or `--version` is 2. |
| 79 | Outputs and stale files | On exit 1 only the report is written, and only when a report path is configured. On exit 2 nothing is written. Files are first written to `<name>.<guid>.tmp` and moved into place when all exist. The tool never deletes an output of an earlier run, so the exit code is the result, not the presence of a file. |
| 80 | List options and precedence | A CLI `--input` or `--exclude` replaces the config list. A CLI scalar overrides the config value. A repeated scalar option: the last wins. Output path precedence per file: explicit CLI path, `--output-dir` default name, explicit config path, config `output.directory` default name. The put-schema file has no default. Two outputs with one path are exit 2. Exclude globs apply to every input and config source folder. |
| 81 | Text and file format of outputs | The library's text outputs have no trailing newline. The tool writes UTF-8 without a byte order mark, LF line breaks and one trailing `\n`. Merged schema keys are sorted ordinally at every depth. `PutSchemaJson()` is `{"cedarJson": "<compact schema escaped>"}`, pretty printed. |
| 82 | Cedar CLI integration | `--cedar-validate` writes the schema and the statements to a temporary folder, runs `cedar validate --schema <f> --schema-format json --policies <f>` through `ProcessStartInfo.ArgumentList` (no shell, no timeout) and deletes the folder. A non-zero exit is `CEDARM040`, with the trimmed output and the temporary path shown as `<temp>`. `--cedar-path` or `cedar.path` with a separator is a file that must exist, a bare name is looked up on `PATH`, and a missing binary is exit 2 before anything is written. |
| 83 | Limits | Whole numbers of 0 or more, from `--max-*` or `limits`. A limit of 0 always fails when the thing exists. The defaults are 100000, 100, 10000 and 40. |
### Alpha preparation (seventh slice)
Rows 84 to 93 are the smallest option for points that the alpha-preparation brief left open. They are not decided.
| # | Point | Proposal |
|---|-------|----------|
| 84 | Placeholder projects | `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` stay in the solution with their test projects. The CDK project has `IsPackable` false and no `GeneratePackageOnBuild`, and `release.yml` has no pack step for it. A pack step per shipped project stays the guard: the release workflow does not check that the set of packages is exactly three. |
| 85 | Roadmap entry | `docs/ROADMAP.md` has a "Wanted soon" section for the Lambda wrapper and the CDK construct. It states the wish and the placeholder projects, and no design. |
| 86 | Private security channel | GitHub private vulnerability reporting only. `SECURITY.md` has no email address, and the repository setting "Private vulnerability reporting" is a manual setup step. |
| 87 | Input of `verify.sh` | One folder with `put-schema.json` and `merged.cedarpolicies.json` (file names overridable with `--schema` and `--policies`), the output of `cedar-merge merge --put-schema-out`. The script needs `jq` and the AWS CLI and is bash. |
| 88 | Credentials and confirmation in `verify.sh` | `--profile` (or `AWS_PROFILE`, or `AWS_ACCESS_KEY_ID` present) and `--region` (or `AWS_REGION`, `AWS_DEFAULT_REGION`) are required. The script never reads or prints credential values. A real run looks up the account id with `sts get-caller-identity`, prints it with the region and asks for `yes` (or takes `--yes`, and refuses without a terminal otherwise). `--dry-run` needs no confirmation, no credentials check beyond the arguments, and calls nothing. |
| 89 | Policy descriptions in the temporary store | A static policy or template is created with the description `<name>`, or `<name>: <description>`, cut to 150 characters, because Verified Permissions generates the policy id and the name would otherwise be lost. The temporary store has the description `oproto-cedar-verify-<UTC time>`. If the script fails after all calls, it still deletes the store from an `EXIT` trap. |
| 90 | Where the AOT smoke test lives | `tests/aot-smoke`, outside `Oproto.Cedar.sln`, so `dotnet build`, `dotnet test` and the release build need no native toolchain. It is wired into CI as the `aot-smoke` job in `test.yml` and run locally with `tests/aot-smoke/run.sh`. It uses project references, not packed packages: this tests the code of the commit, and the packed package adds only the build task, which has no AOT relevance. |
| 91 | What the smoke test asserts | The fragment constants are present, a merge of an owner fragment and the generated fragment succeeds and has both namespaces, the put-schema document has `cedarJson`, and a merge without the owner reports a diagnostic and does not throw. It prints one PASS line and exits 1 with `FAIL:` lines otherwise. `run.sh` also checks the exit code and the PASS line. |
| 92 | Warnings in the smoke test | `TreatWarningsAsErrors`, `ILLinkTreatWarningsAsErrors` and `TrimmerSingleWarn=false`, so every trim or AOT warning in a library is its own error. Checked by adding a `JsonSerializer.Serialize` call to `CedarMerger.Merge` for one run: the publish failed with IL2026 and IL3050, and the change was reverted. `NU1903` is excluded from the errors, because the SDK pins the `Microsoft.DotNet.ILCompiler` package and the pinned version of SDK 10.0.101 has an advisory. The package is a build tool of the smoke test and is not shipped. |
| 93 | AOT claim in the documentation | Verified: `Oproto.Cedar` (with its generator output) and `Oproto.Cedar.Merge` under `PublishAot` on the platform of the run (macOS arm64 locally, Linux in CI). Not claimed: `Oproto.Cedar.Merge.Tool`, `Oproto.Cedar.Build` and the generator (a build-time component), and Windows. The job is not added to the required status checks. |
### Policy names and the empty `appliesTo` probe (eighth slice)
Rows 94 to 102 are the smallest option for points that the brief left open. They are not decided. Row 94 is the decision made with the maintainer, as the brief records it.
| # | Point | Proposal |
|---|-------|----------|
| 94 | Where the policy name check lives | In the `verified-permissions` profile of `Oproto.Cedar.Merge`, not in the generator, which does not know its target. It runs in the profile stage, on the merged manifest, so it is gated like the other profile checks (not run when an earlier stage had errors) and a policy that several sources declare identically is checked once. Implemented. |
| 95 | Rule | A policy name, static or template, may only contain `a-z`, `A-Z`, `0-9`, `-`, `/` and `_`, and may have at most `MaxPolicyNameLength` characters. This is the pattern `[a-zA-Z0-9-/_]*` and the length of 150 characters of the API reference. The `name/` prefix is added by the deploy step and is not part of the manifest name. |
| 96 | Default length | 145: 150 minus the 5 characters of `name/`. It is conservative because it is not known whether the service counts the prefix toward the 150. |
| 97 | Names of the limit | Library: `ProfileLimits.MaxPolicyNameLength`. Command line: `--max-policy-name-length <n>`. Config file: `limits.maxPolicyNameLength`. Same style as the other limits: a whole number of 0 or more, a negative or non-numeric value is exit 2, a value equal to the limit passes. A limit of 0 fails every policy. |
| 98 | Diagnostic code and shape | `CEDARM035` (`MergeCodes.InvalidPolicyName`), the next free code in the profile range. One diagnostic per offending policy, also when both rules are broken (the message gives both reasons). Sources are the sources of the policy, the path is `/policies/<name>` (JSON Pointer escaped), as for `CEDARM033`. The message lists each offending character once, in order of appearance, with its code point. |
| 99 | Length unit | `string.Length`, so UTF-16 code units. For a name with characters outside the Basic Multilingual Plane this counts two per character. Such a name is rejected for its characters anyway. |
| 100 | The empty `appliesTo` probe | A hand-written fragment folder `tests/fixtures/cedar/probe-empty-applies-to` with `Probe.cedarschema.json` and `Probe.cedarexternals.json` (no policies file, because no policy is needed). Namespace and assembly `Probe`, one entity type `Subject` and two actions: `probeNoPrincipalNoResource` (both arrays empty) and `probeNoResource` (principal `Probe::Subject`, empty `resourceTypes`). The files are the generator output for a C# source in `ProbeFixtureTests`, and the test fails when they differ. The generator tests copy the folder to their output directory for that. `validate.sh` merges it with the example and the identity fixture into `artifacts/cedar/with-probe` and validates with the Cedar CLI, after the existing checks. The probe was run against the service on 2026-12-04 and `put-schema` accepted it. |
| 101 | Where the probe steps are | `docs/merge/verify-with-verified-permissions.md`. The probe is copied into `artifacts/cedar/fragments/probe` by hand before the merge, so `verify.sh` and the main example stay unchanged. A failure at `put-schema` is the finding. |
| 102 | "A single project" section | In `docs/merge/README.md`, after "A first run". Checked by running the tool: the identity fixture and the probe merge alone and write the put-schema file, and the billing fragments alone fail with `CEDARM022` for `Identity::User` and `Identity::Tenant`. |
### Still open after the third slice
- Whether Amazon Verified Permissions accepts annotations in static policies. The generator writes none, and the Cedar CLI 4.15.0 accepts them. Not run against the service. Empty `principalTypes` or `resourceTypes` in `appliesTo` are confirmed: the probe of row 100 was accepted by `put-schema` on 2026-12-04.
- Policy names across repositories: a collision with different content is `CEDARM011` in the merge tool, and an identical declaration collapses. Verified Permissions generates policy IDs on creation, but `create-policy` and `create-policy-template` accept a `name`: it is unique in the policy store, a repeat is a `ConflictException`, and it stands in for the policy ID as `name/<name>`. A manual run confirmed this. The service requires the value to start with `name/` ("Name must start with 'name/' prefix"), so the manifest name `Foo` is sent as `name/Foo`. A later deploy step can therefore create, look up and update policies by the manifest name, with no annotation and no description. The API reference gives a pattern of `[a-zA-Z0-9-/_]*` and 150 characters for the value. A manifest name that breaks that pattern, or is longer than 145 characters (150 minus the prefix, if the limit counts it), would be rejected by the service. The merge tool checks this in the Verified Permissions profile (`CEDARM035`, rows 94 to 99). The pattern and the length are from the API reference and have not been tried against the service, and whether they apply to template names is not verified.
- Whether the name is also embedded in the policy text as an annotation. A fallback is the description.
- Policy templates: a template is emitted as template text with `?principal` and `?resource`. Creating policies linked to a template at runtime is out of scope. The Verified Permissions default is 40 templates per policy store.
- Action groups and `action in [...]`, and decimal, datetime and ipaddr operands in the typed form.
- Whether an IDE keeps stale policy text.
