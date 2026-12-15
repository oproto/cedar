# Project Structure

```
Oproto.Cedar.sln
├── Oproto.Cedar/                  # Core library (packaged, net8.0 and net10.0)
├── Oproto.Cedar.SourceGenerator/  # Roslyn incremental source generator (netstandard2.0, shipped inside Oproto.Cedar)
├── Oproto.Cedar.Build/            # MSBuild task (netstandard2.0, not a package of its own; bundled under build/ in Oproto.Cedar)
├── Oproto.Cedar.Merge/            # Fragment merge library (packaged, net8.0 and net10.0)
├── Oproto.Cedar.Merge.Tool/       # Command-line tool `cedar-merge` (packaged, net8.0 and net10.0)
├── Oproto.Cedar.Merge.Cdk/        # Placeholder for an AWS CDK construct (not packaged, not published)
├── Oproto.Cedar.Merge.Lambda/     # Placeholder for a Lambda function (not packaged, not published)
├── <Project>.UnitTests/           # One test project per library project (net8.0 and net10.0 for the three packable projects)
├── Oproto.Cedar.IntegrationTests/ # Builds sample projects against the local Oproto.Cedar package
└── examples/Oproto.Cedar.Examples/
```

`net8.0` is a transitional target of the three packable projects. The list of target frameworks is `LibraryTargetFrameworks` in `Directory.Build.props`, and every other project builds for `net10.0`.

Outside the solution:
- `tools/docs-validate/` and `tools/docs-validate.Tests/`: documentation validation tool and its tests
- `tests/aot-smoke/`: console project that is published with `PublishAot` and run (`run.sh`). It references `Oproto.Cedar` and `Oproto.Cedar.Merge`, and CI runs it for `net10.0` and for `net8.0` (`run.sh net8.0`)
- `tests/fixtures/cedar/`: the hand-written owner fixture (`identity/Identity.cedarschema.json` and `identity/Identity.cedarexternals.json`), a negative policy and `validate.sh`, which validates the schema and the policies generated for the example with the Cedar CLI in CI
- `docs/`: documentation (`README.md`, `INDEX.md`, `DOCUMENTATION_CHANGELOG.md`, `ROADMAP.md`, `getting-started/`, `schema/`, `policies/`, `merge/`, `design/`, `assets/`)
- `.github/`: workflows, issue and pull request templates, CI/CD guides
- `.kiro/steering/` and `.kiro/hooks/`: agent rules and hooks

The schema side, actions and policies exist. `Oproto.Cedar` holds the attributes (`CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarRecord`, `CedarExternal`, `CedarActions`, `CedarAction`, `CedarPolicy`) and the inert builder types of the typed policy form (`Policy`, `Policy<TPrincipal, TResource>`, `EntityScope`, `ActionScope`, `ScopeClause<T>`, `ActionClause`, `EntityRef<T>`). The generator emits the schema fragment, the external references and the policy manifest as `CedarFragment`, the action constants as `CedarActionNames` and the qualified type names as `CedarTypeNames`. The three classes are in the namespace `<AssemblyName>.Cedar.Generated` of the compiled project (`Model/GeneratedNamespaceRules.cs`, with the MSBuild property `CedarGeneratedNamespace` as override), so two Cedar assemblies never declare the same type. Its code is split into `Analysis/` (`ActionAnalyzer`, `PolicyAnalyzer`, `PolicyTranslator` and the type analysis), `Emit/`, `Model/` (the models and `CedarNames`, the names that the generator matches) and `Diagnostics/`. `Oproto.Cedar.Build` holds the MSBuild task that writes `<AssemblyName>.cedarschema.json`, `<AssemblyName>.cedarexternals.json` and `<AssemblyName>.cedarpolicies.json` to `bin/cedar`. `Oproto.Cedar.Merge` is the merge library (`FragmentSource`, `CedarMerger`, `MergeResult`, `MergeReport`, `FragmentFolder`, the profiles in `Profiles/`, and the internal JSON tree, merger, reference resolver, stub checker and policy merger in `Internal/`). `Oproto.Cedar.Merge.Tool` is the `cedar-merge` command (`Program`, `CommandLine/MergeArguments`, `Configuration/MergeConfig`, `MergeCommand`, `CedarCliValidator`, `OutputWriter`). `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholders with only internal marker types. They stay in the solution with their test projects, are not packed (`IsPackable` is false) and are not published. The documentation is in `docs/merge/`. The design record is in [design/README.md](../../docs/design/README.md).
