# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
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
- The example `Oproto.Cedar.Examples` no longer writes the fragment files in `Program.cs` (it prints the schema). The build task writes them.
- `tests/fixtures/cedar/validate.sh` reads the files from `examples/Oproto.Cedar.Examples/bin/cedar` that the build task wrote, instead of running the example.
- `Oproto.Cedar.Build` is bundled into the `Oproto.Cedar` package. It is still not a package of its own.
- A class or struct with no `[CedarAttribute]` property that is used as an attribute type is now the error `CEDAR007`. It was an empty inline record before. Mark its properties, set `Type` on the property, or put `[CedarRecord]` on the type to keep an empty record.
### Removed
- `CedarPlaceholderAttribute` and its test. The placeholder attribute of the initial scaffold is replaced by the schema attributes.
- `tests/fixtures/cedar/schema.cedarschema.json`, the hand-written schema of the old Cedar fixture check. The check validates the generated schema now.
