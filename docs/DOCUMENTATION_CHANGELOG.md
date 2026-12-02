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
