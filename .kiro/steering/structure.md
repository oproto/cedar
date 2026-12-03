# Project Structure

```
Oproto.Cedar.sln
├── Oproto.Cedar/                  # Core library (packaged)
├── Oproto.Cedar.SourceGenerator/  # Roslyn incremental source generator (netstandard2.0, shipped inside Oproto.Cedar)
├── Oproto.Cedar.Build/            # MSBuild task (netstandard2.0, not a package of its own; bundled under build/ in Oproto.Cedar)
├── Oproto.Cedar.Merge/            # Fragment merge library (packaged)
├── Oproto.Cedar.Merge.Tool/       # Command-line tool (packaged)
├── Oproto.Cedar.Merge.Cdk/        # AWS CDK construct (packaged)
├── Oproto.Cedar.Merge.Lambda/     # Lambda function project (not packaged)
├── <Project>.UnitTests/           # One test project per library project
├── Oproto.Cedar.IntegrationTests/ # Builds sample projects against the local Oproto.Cedar package
└── examples/Oproto.Cedar.Examples/
```

Outside the solution:
- `tools/docs-validate/` and `tools/docs-validate.Tests/`: documentation validation tool and its tests
- `tests/fixtures/cedar/`: hand-written owner fixtures and `validate.sh`, which validates the schema generated for the example with the Cedar CLI in CI
- `docs/`: documentation (`README.md`, `INDEX.md`, `DOCUMENTATION_CHANGELOG.md`, `ROADMAP.md`, `getting-started/`, `schema/`, `design/`, `assets/`)
- `.github/`: workflows, issue and pull request templates, CI/CD guides
- `.kiro/steering/` and `.kiro/hooks/`: agent rules and hooks

The schema side exists: `Oproto.Cedar` holds the attributes (`CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarRecord`, `CedarExternal`) and the generator emits the schema fragment as `Oproto.Cedar.Generated.CedarFragment`. `Oproto.Cedar.Build` holds the MSBuild task that writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json` to `bin/cedar`. The merge projects and the Lambda project have only internal marker types. Actions and policies are not designed in code yet, see [design/README.md](../../docs/design/README.md).
