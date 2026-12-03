# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- **Actions and policies** in `Oproto.Cedar`: the attributes `CedarActions`, `CedarAction` and `CedarPolicy`, and the inert builder types of the typed policy form (`Policy`, `Policy<TPrincipal, TResource>`, `EntityScope`, `ActionScope`, `ScopeClause<T>`, `ActionClause`, `EntityRef<T>`).
- **Actions in the schema**: the generator writes each action of a `[CedarActions]` type (a `const string` or an enum member with `[CedarAction]`) into the `actions` object with its `appliesTo` principal, resource and context types, and emits `Oproto.Cedar.Generated.CedarActionNames` with a constant per action.
- **Policies**: `[CedarPolicy]` on a `const string` (raw Cedar text, a template when it has `?principal` or `?resource`), or on a static property or method that returns `Policy` (typed form, translated to Cedar text at build time). The generator emits the manifest as the fourth constant `CedarFragment.PoliciesJson`.
- **Policy manifest file**: the build task writes `<AssemblyName>.cedarpolicies.json` next to the schema files when the project has policies. The targets delete a stale policies file before the compile, `@(CedarFragmentFile)` includes it, and `CedarActions` and `CedarPolicy` count as Cedar types for the "no CedarFragment" error.
- **Diagnostics `CEDAR008` to `CEDAR012`** for an invalid action, an unsupported policy declaration or expression, an attribute that is not available, a type that is not an entity or stub, and an undeclared action. `CEDAR006` also covers action names, action container names and policy names, and `CEDAR001` also covers a project with only actions or policies.
- **Example and CI check**: `examples/Oproto.Cedar.Examples` declares stubs, a context record, actions in both styles and five policies (raw, template, typed property, typed method with context, typed `Forbid`) with new golden files. `tests/fixtures/cedar/validate.sh` validates the generated policies against the generated schema with the Cedar CLI and has a third negative check (a schema without the actions).
- **Documentation**: the `docs/policies/` pages (Actions and Policies, Actions, Policies), `CEDAR008` to `CEDAR012` in the diagnostics page, updated steering files and the design record rows 28 to 48 under Proposed.
- **Cedar schema attributes** in `Oproto.Cedar`: `CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarRecord` and `CedarExternal`, with the enums `CedarEnumRepresentation`, `CedarType` and `CedarPresence`.
- **Cedar schema source generator**: `Oproto.Cedar.SourceGenerator` emits `Oproto.Cedar.Generated.CedarFragment` with the Cedar JSON schema (`SchemaJson`), the references to types that other projects define (`ExternalsJson`) and the namespace. It maps .NET types to Cedar types, supports enums, records, `MemberOf`, external stubs with a shape and a `From` model check, and is AOT and trimmer safe.
- **Diagnostics `CEDAR001` to `CEDAR006`** for a missing namespace, an unmapped type, a missing enum representation, a mismatch with the `From` model, an invalid `MemberOf` and a duplicate name, with analyzer release files.
- **Example and CI check**: `examples/Oproto.Cedar.Examples` declares a billing model and writes the fragment files. `tests/fixtures/cedar/validate.sh` merges the generated schema with the schemas of the owners and validates it with the Cedar CLI, with two negative checks. The `cedar-validation` job runs it.
- **Documentation**: the `docs/schema/` pages (Cedar Schema, Declaring Entities, Type Mapping, External References, Diagnostics), a compiling quick start, the `## Proposed` section of the design record and the steering files `cedar.md` and `entity-patterns.md`. `tools/docs-validate` has a `Ulid` stand-in fixture and tests for the generator diagnostics.

- **Initial repository scaffold** — Placeholder-level skeleton with no schema or policy API. Projects: `Oproto.Cedar`, `Oproto.Cedar.SourceGenerator`, `Oproto.Cedar.Build`, `Oproto.Cedar.Merge`, `Oproto.Cedar.Merge.Tool`, `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda`, each with a `.UnitTests` project, plus an examples project. Also: GitHub Actions CI/CD workflows, a Cedar CLI validation job for a hand-written fixture, and the `tools/docs-validate` port that compiles documentation snippets, checks banned patterns and checks links. Documentation, steering files, contributing guides and issue and pull request templates were added as well.

- **Diagnostic `CEDAR007`** for a class or struct of the project that is used as the type of a `[CedarAttribute]` property and has no `[CedarAttribute]` property. A type with `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]`, and a property with an explicit `Type`, are not reported.
- **Build task** `Oproto.Cedar.Build.WriteCedarFragmentTask`, bundled in the `Oproto.Cedar` package (`build/Oproto.Cedar.targets`, `build/Oproto.Cedar.Build.dll`). After every build it reads the constants of `CedarFragment` from the compiled assembly and writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json` to `bin/cedar/` (a `$(TargetFramework)` subfolder with `TargetFrameworks`). The properties `GenerateCedarFragment` and `CedarFragmentOutputDirectory` control it. It deletes stale files and fails the build when Cedar types exist and no fragment was generated.
- **`Oproto.Cedar.IntegrationTests`**: builds sample projects offline against the locally packed `Oproto.Cedar` package and checks the files, the properties, the error cases and the package contents.
### Changed
- The `actions` object of the schema is filled from the declared actions. It is an empty object only for a project without actions.
- `tests/fixtures/cedar/identity.cedarschema.json` also declares `Identity::Group`, the attributes `Department` and `Roles` of `Identity::User`, and `Group` as a parent of `User`.
- The example `Oproto.Cedar.Examples` no longer writes the fragment files in `Program.cs` (it prints the schema). The build task writes them.
- `tests/fixtures/cedar/validate.sh` reads the files from `examples/Oproto.Cedar.Examples/bin/cedar` that the build task wrote, instead of running the example.
- `Oproto.Cedar.Build` is bundled into the `Oproto.Cedar` package. It is still not a package of its own.
- A class or struct with no `[CedarAttribute]` property that is used as an attribute type is now the error `CEDAR007`. It was an empty inline record before. Mark its properties, set `Type` on the property, or put `[CedarRecord]` on the type to keep an empty record.
### Fixed
- **Line endings on Windows**: added a `.gitattributes` that pins LF line endings. Two integration tests compare generated JSON with string literals in the test source, and a Windows checkout turned those literals into CRLF, so the tests failed on `windows-latest`.
### Removed
- `tests/fixtures/cedar/policies.cedar` and `tests/fixtures/cedar/billing-actions.cedarschema.json`, the hand-written policy and action of the Cedar fixture check. The check validates the generated ones now.
- `CedarPlaceholderAttribute` and its test. The placeholder attribute of the initial scaffold is replaced by the schema attributes.
- `tests/fixtures/cedar/schema.cedarschema.json`, the hand-written schema of the old Cedar fixture check. The check validates the generated schema now.
