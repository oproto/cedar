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

## [2026-12-02]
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

