# docs-validate

Checks the documentation of this repository against the library as it is today. The documentation is plain markdown with no build step, so wrong examples are otherwise only found by readers.

The tool is a standalone .NET console app (`tools/docs-validate`) with an xunit project (`tools/docs-validate.Tests`). Neither is part of `Oproto.Cedar.sln`, so library builds and tests do not pay for it.

## What it checks

Scan set for every check: `docs/**/*.md`, `README.md`, `PACKAGE_README.md` and `.kiro/steering/*.md`. `.kiro/specs` and `examples/` are not scanned. `--paths` replaces the default set.

| Command | Checks | Ratchet file |
|---|---|---|
| `snippets` | Every `csharp` fence is compiled with Roslyn and the repository's real source generator, against `ProjectReference`s to the library projects. `json` fences are syntax-checked. Other languages are counted and ignored. | `allowlist/snippets.json` |
| `banned` | Removed or incorrect API patterns inside fences (`banned-patterns.json`). | `allowlist/banned.json` |
| `links` | Internal file links and `#anchors` with [lychee](https://lychee.cli.rs) in offline mode. | `allowlist/links.json` |
| `all` | The three checks above, one after the other, with a combined summary and exit code. | |
| `harness --check` | Builds every fixture with the source generator and lists the generated accessors. | |

Snippets compile against `Oproto.Cedar`, `Oproto.Cedar.Merge` and the generator `Oproto.Cedar.SourceGenerator`, which the tool runs for every snippet. The tool also references xunit so test examples compile. Snippets are compiled against `xunit.core` and `xunit.assert` only: the harness leaves out the xunit runner, abstractions and execution assemblies that the test host adds. `using Xunit;` is not a lenient using, so a page must show it.

`Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are not referenced. The harness references every runtime assembly of the tool in each snippet compilation, so referencing the CDK project would put `Amazon.CDK.Lib` into every snippet. Add the project reference to `DocsValidate.csproj` when a document shows that API.

The repository's `banned-patterns.json` has no rules and the three allowlists are empty. Both stay that way until there is something to record. The documentation is expected to compile as written.

### snippets

`docs/DOCUMENTATION_CHANGELOG.md` is not compiled (same exemption as in `banned`). Its Before/After entries quote wrong code and code fragments on purpose, and the repository's documentation rules require a new entry for every correction.

A block fails on any error from the compiler or the generator (a crash such as `CS8785`, or an error inside a generated `*.g.cs`). The generator reports `CEDAR001` to `CEDAR014` as errors (a typed policy that cannot be translated is one of them), and they fail a block with the cause `generator`. Generator diagnostics are not tied to the snippet syntax tree, so the failure line is the first line of the block. The snippet assembly is separate from the fixture assembly, so a block that declares Cedar types needs its own `[assembly: CedarNamespace("...")]`, otherwise it fails with `CEDAR001`. The snippet assembly is named `Billing` (`Prelude.SnippetAssemblyName`), so its generated classes are in `Billing.Cedar.Generated`, the default namespace for that assembly name, and a snippet writes `using Billing.Cedar.Generated;`. Warnings are ignored.

Fragments are wrapped automatically. The block is parsed as a file (usings, types, namespaces, top-level statements). Statements, including `await`, move into an async method of a wrapper class. If that does not parse, the block is retried as class members. If that fails too, the block is a `syntax` failure. `#line` directives map every diagnostic back to `file.md:line`.

The wrapper class derives from the prelude (`DocsHarness.PreludeBase`, declared in the fixture's `Prelude.cs`). The prelude is empty today, so a snippet declares every variable it uses. A snippet's own locals and members shadow prelude variables once there are any.

`--strict-usings` puts only the SDK's implicit usings in scope. Without it, the public namespaces of the `Oproto.Cedar*` assemblies are imported too, because the goal is to find wrong APIs, not missing `using` lines.

Each failure gets a cause (`syntax`, `wrong-api`, `missing-type`, `missing-name`, `generator`, `other`) and a `missingContext` marker. The marker means every error is a name that another block of the same page declares. v1 does not share types between blocks of one page.

Results of the last run, with all diagnostics: `tools/docs-validate/out/snippets-results.json`.

### banned

`banned-patterns.json` lists rules as `{id, regex, description, evidence, replacement}`. `evidence` names the `docs/DOCUMENTATION_CHANGELOG.md` entry or steering section that recorded the correction. Regexes are .NET regexes matched with `Multiline` against a whole fence, so a rule can span lines. `banned-patterns.json` has no rules today because the library has no removed or renamed API. To add a rule, add the entry and a positive and a negative case to `BannedPatternTests`. Those tests use their own rule file, `Samples/banned-patterns.test.json`, so they do not depend on the repository's rules. An empty rule list is valid.

Exempt: fences flagged `skip`, any match that touches a line containing the cross mark (U+274C), and `docs/DOCUMENTATION_CHANGELOG.md`, which quotes old patterns on purpose. Prose outside fences is never scanned.

`.kiro/steering/cedar.md` is the validated API reference. A hit in it is always a new failure. It cannot be allowlisted, and `--update-allowlist` refuses to write while such a hit exists. If a rule hits there, fix the rule.

### links

`links` runs lychee with `tools/docs-validate/lychee.toml`, `--offline` and `--include-fragments`. Links inside code fences are not checked. If lychee is not on `PATH`, the command prints `SKIPPED, install lychee` and exits 0. With `--require-lychee` (or `--ci`) it exits 2 instead. Lychee is found through `--lychee <file>`, then `DOCS_VALIDATE_LYCHEE`, then `PATH`. The CI workflow pins lychee 0.24.2. The documentation domain placeholder `https://TODO-cedar-docs-domain.example` is excluded in `lychee.toml`, so `links --external` does not report it.

`links --external` also checks URLs. It is informational: it is not ratcheted, never writes an allowlist, and exits 1 when anything fails. CI runs it with `continue-on-error`.

## Running locally

Run from anywhere inside the repository (or pass `--root <dir>`):

```bash
dotnet build-server shutdown        # once, and after every source generator change
dotnet run --project tools/docs-validate -c Release -- all
dotnet run --project tools/docs-validate -c Release -- snippets
dotnet run --project tools/docs-validate -c Release -- banned
dotnet run --project tools/docs-validate -c Release -- links --require-lychee
dotnet run --project tools/docs-validate -c Release -- harness --check
dotnet run --project tools/docs-validate -c Release -- snippets --paths docs/getting-started/README.md
dotnet test tools/docs-validate.Tests
```

The first run builds the library projects. A full `snippets` run over the documentation takes about 30 seconds on a developer laptop.

The .NET source generator is cached in memory by the build server. After you change `Oproto.Cedar.SourceGenerator`, run `dotnet build-server shutdown` before the next run, or the tool compiles snippets against the old generator.

## Options

| Option | Applies to | Meaning |
|---|---|---|
| `--paths <p> [<p> ...]` | all checks | Scan these files or directories instead of the default set. A run with `--paths` only touches the allowlist entries of those files. |
| `--root <dir>` | all | Repository root. Default: found from the working directory by `Oproto.Cedar.sln`. |
| `--results <file>` | all | Results JSON. Default: `tools/docs-validate/out/<check>-results.json`. |
| `--allowlist <file>` | all | Allowlist. Default: `tools/docs-validate/allowlist/<check>.json`. |
| `--update-allowlist` | all | Rewrite the allowlist from this run. The only writer. CI never uses it. |
| `--fail-on-stale` | all | Also fail when allowlist entries no longer fail. |
| `--show-new <n>` | all | How many new failures to print (default 40). |
| `--list` | snippets | Only list the fenced blocks by language. |
| `--fixture-dir <dir>` | snippets, harness | Fixture directory. Default: `Fixtures` next to the tool. |
| `--strict-usings` | snippets | Only the SDK's implicit usings are in scope. |
| `--parallelism <n>` | snippets | Compile threads. Default: processor count. |
| `--rules <file>` | banned | Pattern file. Default: `tools/docs-validate/banned-patterns.json`. |
| `--external` | links | Also check external URLs, informational. |
| `--require-lychee` | links | A missing lychee is an error. |
| `--lychee <file>`, `--config <file>` | links | lychee binary and config. |
| `--ci` | all | Implies `--require-lychee`, so CI cannot skip the link check. |
| `--help` | | Print the commands and options. |

`all` accepts the options of the three checks.

## Fence flags

Flags follow the language in the fence's info string:

````markdown
```csharp skip
// Not compiled: pseudo-code, a deliberately wrong example, or a fragment that cannot stand alone
```

```csharp fixture=example
// Compiled against Fixtures/example instead of Fixtures/default
```
````

Both flags can be combined (`csharp skip fixture=x`). Any other flag is a tool error (exit 2) that names the file and line, so a typo cannot silently disable a check.

The alternative is an HTML comment on the nearest preceding non-blank line, which applies to the next fence:

```markdown
<!-- docs-test: skip -->
<!-- docs-test: fixture=example -->
```

GitHub highlights a fence by its first info-string word only and hides HTML comments, so neither form changes the rendered page. Someone who reads the raw markdown sees the flag in both forms. The comment form keeps the fence line itself plain. `skip` also exempts a fence from the `banned` check.

Use `skip` for a block that cannot be valid C# on purpose. Do not use it to hide a wrong API call: fix the example, or leave the failure on the allowlist so it stays visible.

## Harness and fixtures

Fixtures live in `tools/docs-validate/Fixtures/<name>/*.cs`. Each one is compiled once at startup, with the source generator, into an in-memory assembly in the namespace `DocsHarness`. Every snippet is then compiled in its own small compilation that references that assembly. That keeps a type a snippet declares from colliding with a type of the harness.

There is one fixture, `default`. `Prelude.cs` declares an empty `PreludeBase`. `Ulid.cs` declares `System.Ulid`, an empty struct that stands in for the Ulid NuGet type, so a snippet can show a `Ulid` property. The generator maps `Ulid` by type name and has no package dependency.

A fixture replaces the default fixture. It is not added to it. To add a fixture, create `Fixtures/<name>/` with a `Prelude.cs` that defines `PreludeBase` (copy the one from `default`) and any sample types, then run `harness --check`. Reference it with `fixture=<name>`.

Only add domain types and variables that documentation uses for ordinary user code. Do not add members, methods or attributes so that a nonexistent library API compiles. That hides the documentation error the tool exists to find.

## Allowlists and the ratchet

The documentation has known failures today. CI must still be green, so each check compares its failures with a committed allowlist:

- a failure that is not on the list is new and fails the run (exit 1);
- an entry whose failure is gone is stale. It prints a warning, and fails the run only with `--fail-on-stale`.

Keys do not contain line numbers, so edits elsewhere in a file do not disturb them:

| Check | Key |
|---|---|
| `snippets` | `file` + `\|` + first 12 hex digits of the SHA-256 of the block's trimmed lines |
| `banned` | `file` + `\|` + rule id + `\|` + hash of the matched line |
| `links` | `file` + `\|` + link target (repository-relative, with `#fragment`) |

Editing a failing snippet without fixing it makes it a new failure. That is intended: touch a broken example and you fix it.

Never edit the allowlist files by hand. They are written only by `--update-allowlist`, in sorted order, so a diff shows exactly what changed.

The allowlists in this repository are empty and must stay empty. The mechanism exists so that a known failure can be recorded when one cannot be fixed at once (for example a library bug that has a GitHub issue). Burn-down:

1. Fix examples in the documentation (or add `skip` where a block cannot be valid C#).
2. Run `dotnet run --project tools/docs-validate -c Release -- all` and read the `STALE` lines.
3. Regenerate: `... -- snippets --update-allowlist` (also `banned`, `links`), and commit the smaller files together with the documentation fixes.
4. When an allowlist is empty, run with `--fail-on-stale` so it cannot grow back unnoticed.

Never run `--update-allowlist` to get a red run green. Review the new entries in the diff first.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | No new failures. |
| 1 | New failures (or stale entries with `--fail-on-stale`). With `links --external`, any failing link. |
| 2 | Tool or harness error: unknown flag in a fence, a fixture that does not compile, a missing `--paths` file, lychee missing with `--require-lychee`, a crashed lychee. |

`all` returns 2 if any check had a tool error, else 1 if any check had new failures, else 0. One failing check does not stop the others.

## Relation to other checks

- An `ApiConsistencyTests` project does not exist yet. It will be created once the API settles. `docs-validate` already runs `.kiro/steering/cedar.md` through the same harness.
- `docs/DOCUMENTATION_CHANGELOG.md` records corrections. The `banned` rules are derived from its Before blocks, so a correction recorded there can be turned into a rule that stops it from coming back.

## CI

`.github/workflows/docs-validation.yml` runs on pull requests to `main`, `develop`, `release/**` and `hotfix/**` that change the documentation, the steering files, this tool, the shared build props or any library project (not the `*.UnitTests` projects), and on manual dispatch. It builds the tool, runs its tests, runs `all --ci`, then `links --external` as a non-blocking step, and uploads `tools/docs-validate/out/` as the `docs-validation-results` artifact. Do not make it a required status check: a path-filtered workflow that does not run leaves a required check pending.
