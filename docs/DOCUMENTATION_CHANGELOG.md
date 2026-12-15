# Documentation Changelog

This changelog tracks corrections and updates to the Oproto.Cedar documentation.

## Purpose

This file is maintained **separately from the repository `CHANGELOG.md`** to facilitate synchronization with derived documentation maintained by other teams (for example the documentation website at [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example), a placeholder).

The repository `CHANGELOG.md` tracks code changes, new features, and bug fixes. This file specifically tracks:

- Methods, attributes, types and patterns that were removed or renamed in the documentation
- Documented behavior that was wrong and is now corrected (including XML documentation comments that corrected a behavior or contract)
- Functionality that is documented for the first time

It does not record every example that was edited.

## How to Use This Changelog

### For Documentation Maintainers

When syncing derived documentation:

1. Note the date of your last sync
2. Review all entries since that date
3. Apply the same corrections to your derived documentation
4. Update your sync date

### Entry Format

Entries describe concept-level changes, not each example that changed. Derived documentation uses its own sample entities and page layout, so a per-example before/after is not useful. Add an entry when a method, attribute, type or pattern was removed or renamed, when a documented behavior was wrong and is corrected, or when functionality is newly documented. Do not add entries for sample entity renames, self-contained examples, `skip` fences, harness fixtures, link fixes or prose polish. See `.kiro/steering/documentation.md` for the full rule.

Each entry follows this structure:

````markdown skip
## [YYYY-MM-DD]

### Removed or Renamed: concept name

**Affected pages:** `docs/path/to/page.md`, `docs/path/to/other.md`

- `OldMethod(...)` is now `NewMethod(...)`. One sentence on why or what differs.
````

---

## Changelog Entries

<!-- Add new entries below this line, with most recent at the top -->

## [2026-12-14]

### Removed or Renamed: the namespace of the generated classes

**Affected pages:** `docs/schema/README.md`, `docs/schema/declaring-entities.md`, `docs/policies/actions.md`, `docs/policies/README.md`, `docs/getting-started/README.md`, `docs/INDEX.md`, `docs/design/README.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`, `.kiro/steering/structure.md`, `.kiro/steering/tech.md`

- `using Oproto.Cedar.Generated;` is now `using <AssemblyName>.Cedar.Generated;`. `CedarFragment`, `CedarActionNames` and `CedarTypeNames` are in the namespace of the assembly that declares the Cedar types, so two Cedar assemblies never declare the same type and a project that sees the internals of both can use both. `Oproto.Cedar.Generated` does not exist. The examples use an assembly named `Billing`, so they write `using Billing.Cedar.Generated;`.
- The namespace is built from the assembly name: split at each dot, a character that an identifier cannot contain becomes `_`, and a segment that is empty becomes `_`. A segment that starts with a digit or is a C# keyword gets a leading `_` (`My-App` is `My_App.Cedar.Generated`).

### Newly Documented: `CedarGeneratedNamespace` and `CEDAR014`

**Affected pages:** `docs/schema/README.md`, `docs/schema/diagnostics.md`, `docs/INDEX.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`

- The MSBuild property `CedarGeneratedNamespace` replaces the default namespace of the three generated classes. It must be a valid C# namespace, otherwise the generator reports the new error `CEDAR014` ("Generated namespace is not valid") and emits nothing.
- The build task finds `CedarFragment` by its name in any namespace, so the files in `bin/cedar` do not depend on the namespace. More than one `CedarFragment` class in an assembly is a build error.
## [2026-12-09]
### Newly Documented: schema size warning `CEDARM102`
**Affected pages:** `docs/merge/profiles.md`, `docs/merge/cli.md`, `docs/merge/diagnostics.md`, `docs/merge/library.md`, `docs/merge/README.md`, `docs/INDEX.md`, `.kiro/steering/cedar.md`
- The merge tool warns (`CEDARM102`) when the compact merged schema is at or above a percentage of the schema size limit and not above it. The default is 80, set with `--schema-size-warning-percent`, `limits.schemaSizeWarningPercent` or `ProfileLimits.SchemaSizeWarningPercent`. `0` turns it off and `100` never warns. It is not reported together with `CEDARM031`.
### Newly Documented: action sets in typed policies (`a.In(...)`)
**Affected pages:** `docs/policies/policies.md`, `docs/policies/actions.md`, `docs/policies/README.md`, `docs/schema/diagnostics.md`, `docs/ROADMAP.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`
- `a.In(A, B)` in the action scope covers several actions with one policy and is written `action in [Ns::Action::"a", Ns::Action::"b"]`. The arguments are `[CedarAction]` constants, enum members or both, in the order written. A repeated action counts once. `In()` is `CEDAR009`, and an argument that is not a declared action is `CEDAR012`.
- `When<TContext>` can read `c.X` over an action set only when every action declares that same context type. Otherwise the policy gets `CEDAR010` and is written as raw text.
### Corrected Behavior: `action in [...]` is no longer raw text only
**Affected pages:** `docs/policies/policies.md`, `docs/policies/actions.md`, `docs/policies/README.md`, `docs/ROADMAP.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`, `docs/schema/diagnostics.md`
- The pages listed `action in [...]` with the constructs that need raw Cedar text. A list of actions is `a.In(...)` in the typed form. Only `action in Group` (action groups) still needs raw text.
### Newly Documented: several principal and resource types per action (`Principals`, `Resources`)
**Affected pages:** `docs/policies/actions.md`, `docs/policies/policies.md`, `docs/policies/README.md`, `docs/schema/diagnostics.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`
- `[CedarActions]` and `[CedarAction]` take `Principals` and `Resources` (`Type[]`) for an action that applies to several principal or resource types. The schema lists them sorted and distinct. A value on the action replaces the container default for that side, and an empty or `null` array declares nothing.
- The singular and the plural property of one side on one attribute are `CEDAR008`, and so is an array element that is not an entity or stub of the project.
- A typed policy reads only the attributes of the type that its scope names (`r.Is<T>()`). For an attribute that exists on only some of the types, write one policy per type or raw text. A raw policy that reads such an attribute on an unconstrained `resource` fails `cedar validate` (Cedar CLI 4.15.0, exit code 3).
### Newly Documented: `CedarTypeNames` (generated constants for qualified type names)
**Affected pages:** `docs/schema/declaring-entities.md`, `docs/schema/README.md`, `docs/schema/external-references.md`, `docs/schema/diagnostics.md`, `docs/policies/README.md`, `docs/INDEX.md`, `.kiro/steering/cedar.md`
- The generator emits `Oproto.Cedar.Generated.CedarTypeNames`, an `internal static class` with a nested `Entities` (every entity and stub), a nested `CommonTypes` (every record) and `ActionType` (`<namespace>::Action`). Each constant is the qualified Cedar name, so code does not repeat it as a string literal.
- The member of an entity or record is the C# simple name. The member of a stub is its declared name with `::` replaced by `_` (`Identity::User` is `Entities.Identity_User`).
- It is emitted when the project has an entity, record or stub and no `CEDAR` error. A name collision in a nested class, or a member named like its class, is `CEDAR006` ("Entity type constant name", "Common type constant name").
## [2026-12-04]

### Corrected Behavior: supported .NET versions (`net8.0` is transitional)

**Affected pages:** `PACKAGE_README.md`, `README.md`, `docs/getting-started/README.md`, `CONTRIBUTING.md`, `.kiro/steering/cedar.md`, `.kiro/steering/tech.md`, `.kiro/steering/structure.md`, `docs/design/README.md`

- The requirement was ".NET 10". It is ".NET 8 or .NET 10": `Oproto.Cedar`, `Oproto.Cedar.Merge` and the `cedar-merge` tool target `net8.0` and `net10.0`.
- `net8.0` is transitional. It is removed when .NET 8 is no longer supported in AWS Lambda, which is a breaking change for consumers on .NET 8.
- The source generator works with C# 12, the language version of the .NET 8 SDK. A duplicate member name in a fragment is reported as `Duplicate member name '<name>'` (`CEDARM001`) on both frameworks.

### Corrected Behavior: Verified Permissions accepts empty `appliesTo` arrays

**Affected pages:** `docs/merge/verify-with-verified-permissions.md`, `docs/policies/README.md`

- An action without a principal type or without a resource type is written with an empty array on that side. A manual run confirmed that `put-schema` of Amazon Verified Permissions accepts it, under `STRICT` validation. The pages said before that this had not been verified.

## [2026-12-03]
### Corrected Behavior: policy names are checked by the merge tool
**Affected pages:** `docs/policies/README.md`, `docs/merge/profiles.md`, `docs/merge/diagnostics.md`, `docs/merge/cli.md`, `docs/merge/library.md`, `docs/merge/verify-with-verified-permissions.md`
- The policies page said that neither the generator nor the merge tool checks a policy name against the Verified Permissions pattern. The merge tool now does, in the `verified-permissions` profile: a merged policy (static or template) whose name has a character outside `a-z A-Z 0-9 - / _`, or is longer than 145 characters, is `CEDARM035`. The generator still does not check the name.
- The length limit is 145 because the API reference allows 150 characters and the name is sent as `name/<name>`, and it is not known whether the service counts the prefix. It is configurable (`ProfileLimits.MaxPolicyNameLength`, `--max-policy-name-length`, `limits.maxPolicyNameLength`).
- The pattern and the length come from the API reference. They have not been tried against the service, and it is not verified that the same rules apply to the names of policy templates.
### Newly documented: probe for empty `appliesTo` arrays
**Affected pages:** `docs/merge/verify-with-verified-permissions.md`
- A fragment folder with two actions that have an empty `principalTypes` or `resourceTypes` array is merged with the example, and the page lists the steps to put it to the real service and what to record. A failure at `put-schema` is the finding. The probe has not been run.
### Newly documented: merging a single project
**Affected pages:** `docs/merge/README.md`
- A project without stubs can be merged alone and gives the put-schema file. A project with stubs fails with `CEDARM022` until the projects that define the referenced types are merged with it. The merged policy manifest is not deployable as it is: no deploy tool exists, and each policy is created with `create-policy` or `create-policy-template` under the name `name/<policy name>`.
### Corrected Behavior: which projects are packaged
**Affected pages:** `README.md`, `docs/getting-started/README.md`, `docs/ROADMAP.md`, `.kiro/steering/structure.md`, `.kiro/steering/tech.md`, `.kiro/steering/product.md`
- Three packages ship: `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool`. The pages listed `Oproto.Cedar.Merge.Cdk` as packaged and called it "AWS CDK construct for running the merge in AWS". It is a placeholder with no implementation and is not packed or published, like `Oproto.Cedar.Merge.Lambda`.
- The roadmap names a Lambda wrapper for the merge tool and a CDK construct as wanted soon. Neither has a design.
### Newly documented: manual check against Amazon Verified Permissions
**Affected pages:** `docs/merge/verify-with-verified-permissions.md`, `docs/merge/README.md`, `docs/INDEX.md`
- A maintainer-run script creates a temporary policy store, puts the schema and creates every policy and template of the merged output, then deletes the store. The page lists the assumptions that only the real service can confirm (empty `appliesTo` arrays, the put-schema wrapper, how the schema size limit is counted, templates, and acceptance of the generated Cedar text) and what to record.

### Newly documented: what the AOT claim covers
**Affected pages:** `README.md`, `docs/merge/library.md`, `CONTRIBUTING.md`, `.kiro/steering/tech.md`, `.kiro/steering/product.md`, `.github/WORKFLOWS.md`, `.github/CI_CD_GUIDE.md`
- `Oproto.Cedar` (with its generator output) and `Oproto.Cedar.Merge` are published with `PublishAot` and run by a smoke test in CI (`tests/aot-smoke`, on Linux). The pages say which platform was verified. `Oproto.Cedar.Merge.Tool` is a regular .NET tool and is not claimed to be AOT compatible.
### Corrected Behavior: layout of the externals file and the policy manifest
**Affected pages:** `docs/schema/external-references.md`, `docs/policies/README.md`, `docs/merge/inputs.md`, `.kiro/steering/cedar.md`, `docs/design/README.md`
- Both files now start with `"formatVersion": 1` and `"assembly": "<compilation assembly name>"`, then `namespace` and the list (`externalTypes` or `policies`). The pages showed `{"namespace", ...}` only. The schema file has neither member. There is no package version in any file.
### Newly documented: the merge tool and library
**Affected pages:** `docs/merge/README.md`, `docs/merge/inputs.md`, `docs/merge/merge-rules.md`, `docs/merge/profiles.md`, `docs/merge/cli.md`, `docs/merge/ci-recipe.md`, `docs/merge/library.md`, `docs/merge/diagnostics.md`, `docs/INDEX.md`, `docs/getting-started/README.md`, `docs/schema/README.md`, `.kiro/steering/cedar.md`
- `cedar-merge merge` combines the fragments of several projects: source discovery and naming, merge rules (dedupe, conflicts, reference and stub checks, policy merge), the Verified Permissions profile with its limits and how to change them, outputs (schema, merged manifest, report, put-schema file), exit codes 0, 1 and 2, and an optional `cedar validate` run.
- `Oproto.Cedar.Merge` is documented as a library: `CedarMerger`, `FragmentFolder`, `MergeResult`, the report and a custom `ITargetProfile`.
- The merge diagnostics `CEDARM001` to `CEDARM101` are documented with cause and fix.
- A stub with properties is now checked against the owner's definition by the merge tool (`CEDARM021`). `docs/schema/external-references.md` and `.kiro/steering/entity-patterns.md` said that the check was only intended.
- The check for a policy template whose principal or resource is unconstrained is not implemented. The pages say so and name the Cedar CLI and Verified Permissions as the check.
### Removed or Renamed: the `jq` stand-in for the merge tool
**Affected pages:** `docs/schema/external-references.md`, `docs/schema/README.md`, `docs/policies/README.md`, `.kiro/steering/cedar.md`
- `jq -s '.[0] * .[1]' a.cedarschema.json b.cedarschema.json` is now `cedar-merge merge --input <folder> --output-dir <folder>`. The `jq` merge overwrote a type that two fragments defined differently, and it checked no reference. The tool reports `CEDARM010` and the unresolved references. Joining the statements of one manifest with `jq -r` for a single project is unchanged.
- "The merge tool is not implemented" and "does not exist yet" are removed from the pages. The CDK construct and the Lambda function are still not implemented.
### Corrected Behavior: base classes of referenced assemblies are read
**Affected pages:** `docs/schema/declaring-entities.md`, `docs/schema/diagnostics.md`, `docs/schema/external-references.md`, `docs/policies/actions.md`, `docs/policies/policies.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`, `docs/design/README.md`
- The pages said that a base class from another assembly with marked properties is `CEDAR013`, because Cedar attributes of referenced assemblies are not read. The generator now flattens the marked properties of a base class of a referenced assembly like those of a base class of the project, including the `Name`, `Type` and `Presence` options, overrides and multi-level chains. Cedar attributes on type declarations (`[CedarEntity]`, `[CedarRecord]`, `[CedarExternal]`) of other assemblies are still not read.
- `CEDAR013` now applies to a generic base class with marked properties, a base class that does not resolve, and a marked property of a library base class whose type is a record, entity or stub of another assembly (or another class of another assembly with marked properties). Scalars, collections of scalars, nullable forms and enums are supported.
- `CEDAR010` for a typed policy no longer rejects an attribute that a base class of a referenced assembly declares.
### Newly documented: a shared contracts library for base classes
**Affected pages:** `docs/schema/declaring-entities.md#base-classes-from-a-library`, `docs/policies/actions.md#sharing-context-fields-from-a-contracts-library`
- A library that references `Oproto.Cedar` can declare a base class with `[CedarAttribute]` properties, for example a shared `CallerContext`, and several projects derive their records and entities from it. A library that declares only base classes needs no `[CedarNamespace]`. A library with Cedar types of its own needs one (`CEDAR001`). A library compiled without nullable reference types has no optional `string?`, so `Presence` or `int?` is used instead. Problems with a library property are reported on the derived type.
## [2026-12-02]
### Corrected Behavior: inherited properties are exported
**Affected pages:** `docs/schema/declaring-entities.md`, `docs/schema/diagnostics.md`, `docs/policies/policies.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`, `docs/design/README.md`
- The pages said that only properties declared on the class itself are exported and that inherited properties are not. A marked instance property that a type declares or inherits from a base class of the project is exported now. This applies to `[CedarEntity]` types, `[CedarRecord]` types (action contexts included) and plain classes used as inline records, and to the attribute paths of typed policies. Stubs (`[CedarExternal]`) still export only the properties that they declare.
- `CEDAR007` no longer applies to a type whose only marked properties are inherited. `CEDAR010` no longer lists "declared on a base class" as a reason.
### Newly documented: base classes and shared context
**Affected pages:** `docs/schema/declaring-entities.md#base-classes`, `docs/policies/actions.md#sharing-context-fields`, `docs/schema/diagnostics.md#cedar013`
- A plain abstract class (no Cedar attribute) can hold marked properties that several records or entities share, for example the context of every action. The generator copies them into each derived type, because a Cedar schema cannot express inheritance. Overrides count once, a hiding property with the same attribute name is `CEDAR006`, and interfaces are not flattened.
- New diagnostic `CEDAR013` (Base class cannot be read): a base class of another assembly or a generic base class that has marked properties, or a base class that does not resolve. Cedar attributes of referenced assemblies are not read yet.
### Newly documented: access token claims as a shared context
**Affected pages:** `docs/policies/actions.md#recipe-access-token-claims-as-shared-context`
- A copyable recipe declares the claims of a Verified Permissions access token (`scope` as a set of strings, `client_id`, an optional `custom:tenant`) in a record that is a shared base of the action contexts. `Name` writes claim names that C# cannot use as property names, and a typed policy writes a name that is not a plain identifier in bracket notation, for example `context.token["custom:tenant"]`. Oproto.Cedar ships no claim types.
### Newly documented: actions
**Affected pages:** `docs/policies/actions.md`, `docs/policies/README.md`, `docs/schema/README.md`, `docs/getting-started/README.md`, `docs/INDEX.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`

- An action is a field with `[CedarAction]` in a type with `[CedarActions]`. Two styles: a `const string` (the value is the Cedar action name) and an enum member (the member name is the Cedar action name).
- `Principal`, `Resource` and `Context` are defaults on `[CedarActions]` and can be overridden on `[CedarAction]`. The schema `actions` object has `appliesTo` with `principalTypes`, `resourceTypes` and an optional `context`. A missing principal or resource is an empty array.
- The generator emits `Oproto.Cedar.Generated.CedarActionNames`, an `internal static class` with one nested class per `[CedarActions]` type and one `const string` per action.

### Newly documented: policies and the policy manifest
**Affected pages:** `docs/policies/policies.md`, `docs/policies/README.md`, `docs/schema/README.md`, `docs/getting-started/README.md`, `docs/INDEX.md`, `README.md`, `PACKAGE_README.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`

- A policy is a member with `[CedarPolicy]` (`Name`, `Description`). Raw Cedar text is a `const string`. A raw policy that contains `?principal` or `?resource` is a template.
- The typed form is a static property or method that returns `Policy`, built with `Policy.Permit` or `Policy.Forbid`, the scopes `Any`, `Is<T>`, `In`, `IsIn<T, TParent>` and `Equals`, `Policy.Entity<T>("id")`, and `When`, `Unless` and `When<TContext>`. The generator translates it to Cedar text. The page lists the expressions that are allowed. Everything else is the error `CEDAR009` and goes to raw text.
- The build writes `<AssemblyName>.cedarpolicies.json`, a manifest `{namespace, policies: [{name, kind, description?, statement}]}`, and `CedarFragment.PoliciesJson` carries it. Both exist only when the project has a policy. The statements have no annotations.
- The diagnostics `CEDAR008` to `CEDAR012` are documented in `docs/schema/diagnostics.md`. `CEDAR006` also covers duplicate action names, action container names and policy names, and `CEDAR001` also applies to a project that declares only actions or policies.

### Corrected Behavior: status of actions and policies, and the `actions` object
**Affected pages:** `docs/design/README.md`, `docs/design/api-draft.md`, `docs/getting-started/README.md`, `docs/README.md`, `docs/schema/README.md`, `README.md`, `PACKAGE_README.md`, `.kiro/steering/product.md`, `.kiro/steering/structure.md`, `.kiro/steering/documentation.md`

- The pages said that actions and policies are not implemented, and that `actions` in the schema is always an empty object. Both are implemented. `actions` has one entry per declared action and is empty only when the project declares none.
- `CedarFragment` has a fourth constant, `PoliciesJson`, when the project has a policy. The merge tool, target profiles, `TimeOnly` and `Dictionary` are still not implemented.

### Corrected Behavior: `GenerateCedarFragment=false` and stale files
**Affected pages:** `docs/schema/README.md`, `docs/design/README.md`

- The pages said that `GenerateCedarFragment=false` leaves no stale file. The setting turns the targets off completely, so they neither write nor delete, and files of an earlier build stay. A failed build or a project that lost its Cedar types still leaves no stale file.

### Newly documented: the build task and the output files
**Affected pages:** `docs/schema/README.md`, `docs/getting-started/README.md`, `docs/INDEX.md`, `README.md`, `PACKAGE_README.md`, `.kiro/steering/cedar.md`
- A build task in the `Oproto.Cedar` package writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json` to `bin/cedar/` after every build, with one trailing newline. Only a direct reference to `Oproto.Cedar` gets it.
- `GenerateCedarFragment` (default `true`) turns it off. `CedarFragmentOutputDirectory` (default `$(BaseOutputPath)cedar`) moves the files. With `TargetFrameworks`, each framework writes to a subfolder.
- Stale files are deleted before each build. The build fails when Cedar types exist and the generator produced no `CedarFragment`.
### Removed or Renamed: the project writes the fragment files
**Affected pages:** `docs/schema/README.md`, `.kiro/steering/cedar.md`
- The pages showed a snippet that writes `CedarFragment.SchemaJson` and `ExternalsJson` with `File.WriteAllText` and said that the project writes the files itself. The build task writes them now. The `CedarFragment` constants stay as what the task reads.

### Corrected Behavior: a type without Cedar properties as an attribute type

**Affected pages:** `docs/schema/diagnostics.md`, `docs/schema/declaring-entities.md`, `docs/schema/type-mapping.md`, `docs/schema/README.md`, `docs/INDEX.md`, `docs/design/README.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`

- The pages said that a class or struct of the project without a `[CedarAttribute]` property becomes an inline record with empty `attributes`. That type is now the error `CEDAR007`, reported on the property. An intentionally empty record takes `[CedarRecord]`, and an explicit `Type` on the property skips the check.
- The diagnostics are `CEDAR001` to `CEDAR007`. `CEDAR007` is documented in `docs/schema/diagnostics.md`.

## [2026-12-01]

### Newly documented: Cedar schema declaration

**Affected pages:** `docs/schema/README.md`, `docs/schema/declaring-entities.md`, `docs/schema/type-mapping.md`, `docs/schema/external-references.md`, `docs/schema/diagnostics.md`, `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md`

- The Cedar schema API is documented: the assembly attribute `CedarNamespace`, entities with `CedarEntity` and `CedarAttribute` (opt-in per property), enums with `CedarEnum`, records with `CedarRecord`, and references to types of other projects with `CedarExternal` and `MemberOf`.
- The generated class `Oproto.Cedar.Generated.CedarFragment` carries the schema, the references and the namespace as constants. The two output files are `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json`. See `docs/schema/README.md`.
- The type mapping table is documented in `docs/schema/type-mapping.md`.
- The diagnostics `CEDAR001` to `CEDAR006` are documented in `docs/schema/diagnostics.md`.
- The open choices of the first implementation are recorded in the `Proposed` section of `docs/design/README.md`.

### Corrected Behavior: status of the schema API

**Affected pages:** `docs/design/README.md`, `docs/design/api-draft.md`, `docs/getting-started/README.md`, `docs/README.md`, `README.md`, `PACKAGE_README.md`

- The pages said that nothing was implemented and that no schema or policy API existed. The schema side exists. Actions, policies, the merge tool, target profiles, `TimeOnly` and `Dictionary` are still not implemented.
- `docs/getting-started/README.md` has a quick start that compiles.

