# Documentation Standards

This steering file defines documentation standards for Oproto.Cedar to ensure consistency, accuracy, and proper attribution across all documentation.

## API Style Priority

The schema and action APIs are attribute based and have one style. Policies have a raw-text form and a typed form. `docs/policies/policies.md` presents raw text first and the typed form second, and the order may change once the design settles. Examples may only show APIs that exist and compile.

## Method Verification Rules

When documenting or verifying that API members exist, check ALL of these sources:

1. **Generated Code**: Check the generated output under `obj/` for source-generated members
2. **Oproto.Cedar Library**: Check the public types of the `Oproto.Cedar` project
3. **Source Generator**: Check what `Oproto.Cedar.SourceGenerator` emits
4. **Merge Libraries**: Check `Oproto.Cedar.Merge` and the projects built on it

### Verification Process
- Never assume a member doesn't exist based on checking only one source
- Generated code can add members that are not visible in the library source

## Organization Attribution Requirements

All main documentation files (README.md, docs/README.md) must include proper attribution.

### Required Attribution Elements

1. **Organization**: Oproto Inc
2. **Company Website**: https://oproto.com
3. **Developer Portal**: https://oproto.io
4. **Documentation Site**: https://TODO-cedar-docs-domain.example (placeholder)
5. **Maintainer**: Dan Guisinger (https://danguisinger.com)

### Standard Attribution Block

Use this format in README and documentation landing pages:

```markdown
## About

**Oproto.Cedar** is developed and maintained by [Oproto Inc](https://oproto.com), 
a company building modern SaaS solutions for small business finance and accounting.

### Links
- 🏢 **Company**: [oproto.com](https://oproto.com)
- 👨‍💻 **Developer Portal**: [oproto.io](https://oproto.io)
- 📚 **Documentation**: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example)

### Maintainer
- **Dan Guisinger** - [danguisinger.com](https://danguisinger.com)
```

### Attribution Placement
- Root `README.md`: Include full attribution block
- `docs/README.md`: Include consistent attribution mirroring root README
- Package metadata: Include organization in NuGet package properties


## Code Example Standards

### General Guidelines
- Show only APIs that exist and compile
- Include necessary `using` statements when relevant
- Use realistic, meaningful variable names
- Provide complete, compilable examples
- Add comments explaining the approach being demonstrated

### Example Structure
```csharp skip
// Brief comment explaining what this example demonstrates
using Oproto.Cedar;

// Setup code if needed

// The actual operation being demonstrated
```

### Code Block Formatting
- Use `csharp` language identifier for C# code blocks
- Use `bash` for command-line examples
- Use `json` for configuration examples
- Indent consistently (4 spaces)

## Documentation Update Guidelines

### When to Update Documentation

Documentation MUST be updated when:
1. **New Public APIs**: Any new public method, class, or interface
2. **Signature Changes**: Method parameter changes, return type changes
3. **Deprecations**: Mark deprecated APIs with migration guidance
4. **New Attributes**: Any new attribute that affects entity behavior
5. **Builder Modifications**: Changes to builder patterns
6. **Breaking Changes**: Any change that affects existing user code

### Changelog Requirements

The `CHANGELOG.md` file MUST be updated as part of every pull request that includes:
- New features or functionality
- Bug fixes
- Breaking changes
- Deprecations
- Performance improvements
- Documentation improvements (significant ones)

**Changelog Format**: Follow [Keep a Changelog](https://keepachangelog.com/) conventions with sections for Added, Changed, Deprecated, Removed, Fixed, and Security.

**PR Requirement**: Pull requests will not be merged without an appropriate changelog entry.

### Documentation Changelog Requirements

In addition to the repository `CHANGELOG.md`, a separate **Documentation Changelog** is maintained at `docs/DOCUMENTATION_CHANGELOG.md`. This file is distinct from the repository changelog and serves a specific purpose:

**Purpose**: The documentation changelog records concept-level changes, enabling teams maintaining derived documentation (e.g., documentation website) to synchronize their content. Derived documentation uses its own sample entities and page layout, so entries describe what changed, not the exact wording or code of each example in this repository.

**When to Update**: Add an entry when a documentation change is one of these:
- A method, attribute, type or pattern was removed or renamed: give the old and new form once and list the affected pages
- A documented behavior was wrong and is now corrected: state the correct behavior. This includes an XML documentation comment in source code that was changed to correct a behavior or contract
- Functionality is newly documented: describe it and point to the page that covers it

**When NOT to Update**: Do not add an entry for:
- Sample entity renames or other changes to example data
- Making examples self-contained (declaring entities, adding usings, renaming locals)
- Adding `skip` fences, harness fixtures or allowlist changes
- Link or anchor fixes
- Prose polish, including wording-only changes to XML documentation comments
- Per-snippet changes that do not change a concept

**Entry Format**: Group entries per concept, not per file or per snippet. Each entry MUST include:
1. **Date**: The date of the change (YYYY-MM-DD format) as the `## [date]` heading
2. **Concept**: A heading naming the concept (for example "Removed or Renamed: ..." or "Corrected Behavior: ...")
3. **Affected pages**: The pages where the concept appears
4. **Change**: One bullet per change. Show a compact old and new pattern only where a method or pattern changed

**Example Entry**:
````markdown skip
## [2024-12-01]

### Removed or Renamed: `OldMethod()` on a builder

**Affected pages:** `docs/example/PageOne.md`, `docs/example/PageTwo.md`

- `builder.OldMethod()` is now `builder.NewMethod()`. `OldMethod()` does not exist on the builder.
````

**Important Distinction**: 
- `CHANGELOG.md` (repository root): Tracks code changes, features, bug fixes
- `docs/DOCUMENTATION_CHANGELOG.md`: Tracks concept-level documentation changes for derived documentation

### Documentation Review Checkpoints
- Before each release, review documentation accuracy
- After significant feature additions
- When user feedback indicates confusion
- Quarterly documentation audits

## Documentation Validation

`tools/docs-validate` compiles the C# snippets in `docs/**`, `README.md`, `PACKAGE_README.md` and `.kiro/steering/*.md` against the real library and source generator, checks the documentation for banned (removed) API patterns, and checks internal links. See [tools/docs-validate/README.md](../../tools/docs-validate/README.md) for the full reference.

```bash
dotnet run --project tools/docs-validate -c Release -- all
```

The run takes about 40 seconds. It MUST pass before a change is merged when the change touches:

- `docs/**`, `README.md`, `PACKAGE_README.md` or `.kiro/steering/**`
- the public API, or generator output, that the documentation shows

### Fence Flags

A `csharp` fence compiles against the standard harness by default. Two flags change that:

````markdown skip
```csharp skip
// Not compiled
```
```csharp fixture=example
// Compiled against tools/docs-validate/Fixtures/computed-keys
```
````

- `skip` is legitimate for deliberately wrong (❌) examples, abridged generated listings and pseudo-code.
- `skip` is not a way to hide a snippet that is meant to be valid. Fix that snippet.
- `fixture=<name>` selects a shared harness from `tools/docs-validate/Fixtures`.

### Allowlists

Known failures are recorded in `tools/docs-validate/allowlist/*.json`, and only new failures fail the run.

- Never edit the allowlist files by hand. Regenerate them with `--update-allowlist`, as described in the tool README.
- Allowlists never grow. A pull request MUST NOT add allowlist keys.
- If a snippet fails because of a library bug, do not rewrite it to work around the bug. File a GitHub issue, leave the snippet on the allowlist, and mention the issue number in the pull request.

### Writing Examples

- Show only APIs that exist and compile (see API Style Priority above).
- Do not add a sentence saying that a setting or API does not exist, except in troubleshooting entries and migration pages.
- Do not invent helper classes only to wrap a trivial call.
- The concept-level changelog policy in "Documentation Changelog Requirements" applies to these changes.
- New public API or changed behavior also needs the documentation, `cedar.md` and `ApiConsistencyTests` updates described in "Steering Document Synchronization" below.

## Agent Hook Decision

Automatic agent hooks for documentation updates are not used. Documentation needs human judgment and public API changes are infrequent. Update the documentation in the same PR as the API change and review it with the PR checklist. The only hook is `.kiro/hooks/check-configure-await.kiro.hook`, which reminds about `.ConfigureAwait(false)`.

## Steering Document Synchronization (cedar.md)

The `.kiro/steering/cedar.md` file is a compact API reference for AI assistants in consuming projects. It covers the schema, action and policy API that exists today and must stay synchronized with the actual API surface. Extend it when the merge tool is implemented.

- Update it whenever the public API changes.
- Keep it under 500 lines. Run `wc -l .kiro/steering/cedar.md`. If it is over 500 lines, consolidate or remove less critical examples.
- An `ApiConsistencyTests` project does not exist yet. It will be created once the API settles, so that every pattern in `cedar.md` has a compile-time test.
