# Project Structure

```
Oproto.Cedar.sln
├── Oproto.Cedar/                  # Core library (packaged)
├── Oproto.Cedar.SourceGenerator/  # Roslyn incremental source generator (netstandard2.0, shipped inside Oproto.Cedar)
├── Oproto.Cedar.Build/            # MSBuild task (netstandard2.0, not packaged)
├── Oproto.Cedar.Merge/            # Fragment merge library (packaged)
├── Oproto.Cedar.Merge.Tool/       # Command-line tool (packaged)
├── Oproto.Cedar.Merge.Cdk/        # AWS CDK construct (packaged)
├── Oproto.Cedar.Merge.Lambda/     # Lambda function project (not packaged)
├── <Project>.UnitTests/           # One test project per library project
└── examples/Oproto.Cedar.Examples/
```

Outside the solution:
- `tools/docs-validate/` and `tools/docs-validate.Tests/`: documentation validation tool and its tests
- `tests/fixtures/cedar/`: hand-written Cedar fixture validated by the Cedar CLI in CI
- `docs/`: documentation (`README.md`, `INDEX.md`, `DOCUMENTATION_CHANGELOG.md`, `ROADMAP.md`, `getting-started/`, `assets/`)
- `.github/`: workflows, issue and pull request templates, CI/CD guides
- `.kiro/steering/` and `.kiro/hooks/`: agent rules and hooks

The projects are a skeleton: the library has one placeholder attribute, the generator is empty and the other projects have only internal marker types. No schema or policy design exists yet.
