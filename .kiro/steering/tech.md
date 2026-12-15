# Technology Stack

## Framework & Runtime
- **.NET 10 SDK**. `net10.0` is the primary target framework. `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool` also target `net8.0`, so services that still run on .NET 8 can use them. `net8.0` is transitional: it is removed when .NET 8 is no longer supported in AWS Lambda.
- The list is `LibraryTargetFrameworks` (`net8.0;net10.0`) in `Directory.Build.props`. A multi-targeted project clears `TargetFramework` and sets `TargetFrameworks` to that list. Every other project keeps the single `net10.0` of `Directory.Build.props`. The unit test projects of the three packable projects use the same list, so they run on both frameworks.
- **C# 14** (`LangVersion` 14.0) with nullable reference types enabled. The libraries must compile for `net8.0` too, so do not use an API that exists only on .NET 9 or later without a conditional compile. A consumer on the .NET 8 SDK uses C# 12, and the generator output must compile there (an integration test checks it).
- `Oproto.Cedar.SourceGenerator` and `Oproto.Cedar.Build` target `netstandard2.0`
- **AOT and trimmer compatible**: `IsAotCompatible`, `IsTrimmable` and `EnableTrimAnalyzer` are set in `Directory.Build.props`. AWS Lambda is a target.
- **AOT is checked** for `Oproto.Cedar` (with its generator output) and `Oproto.Cedar.Merge` by `tests/aot-smoke`, which is published with `PublishAot` and run, for `net10.0` and for `net8.0`. The AOT and trim analyzers run for both frameworks of the libraries. `Oproto.Cedar.Merge.Tool` is a regular .NET tool and is not covered.

## Build System
- **MSBuild** with **NuGet Central Package Management** (`Directory.Packages.props`)
- Version comes from `-p:Version=x.y.z`; local default is `0.0.0-dev`
- Packable projects (`Oproto.Cedar`, `Oproto.Cedar.Merge`, `Oproto.Cedar.Merge.Tool`) use `GeneratePackageOnBuild`, so build in Release with `/maxcpucount:1` before `dotnet pack`. `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholders with `IsPackable` set to false.

## Testing Framework
- **xunit** with **AwesomeAssertions** and **Coverlet** (`coverlet.collector`)
- Test projects are named `<Project>.UnitTests`

## Common Commands

```bash
dotnet restore
dotnet build
dotnet test
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

### Source Generator
The build server caches the source generator in memory. After changing it, run:
```bash
dotnet build-server shutdown
```

### Documentation validation
```bash
dotnet run --project tools/docs-validate -c Release -- all
dotnet test tools/docs-validate.Tests -c Release
```

### Build task output and integration tests
The `Oproto.Cedar.Build` task is bundled into the `Oproto.Cedar` package (`build/Oproto.Cedar.targets`, `build/Oproto.Cedar.Build.dll`). After every build of a project with Cedar types it writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json`, and `<AssemblyName>.cedarpolicies.json` when the project has policies, to `bin/cedar/` (`GenerateCedarFragment`, `CedarFragmentOutputDirectory`). The task finds the generated `CedarFragment` class by name in any namespace: the generated classes are in `<AssemblyName>.Cedar.Generated`, or in the namespace of the property `CedarGeneratedNamespace` (the targets file lists it as a `CompilerVisibleProperty`, and a project that imports the targets file by path gets it the same way). `Oproto.Cedar.IntegrationTests` packs `Oproto.Cedar`, builds small sample projects offline against the local `.nupkg` and checks the output (about 30 seconds):
```bash
dotnet test Oproto.Cedar.IntegrationTests
```
The integration tests also build a consumer for `net8.0` with `LangVersion` 12. The sample for `net8.0` restores the targeting pack of the newest .NET 8 patch from nuget.org (the local package directory stays the only source for `Oproto.Cedar`), so those tests need network access.

### Target frameworks and tests
`dotnet test` runs the unit tests of the three packable projects once per framework. The .NET 8 runtime must be installed to run the `net8.0` runs (`dotnet --list-runtimes`). The other test projects (generator, build task, integration, placeholders) run on `net10.0` only.

### Native AOT smoke test
`tests/aot-smoke` is a console project outside `Oproto.Cedar.sln`, so the normal build needs no native toolchain. It references `Oproto.Cedar` and `Oproto.Cedar.Merge`, declares entities, an action and a typed policy, merges the generated fragment with an owner fragment in memory and prints `AOT smoke test PASS`. A trim or AOT warning is an error. CI runs it on `ubuntu-latest` (job `AOT Smoke Test`, after `apt-get install clang zlib1g-dev`). It is not a required status check. It verifies the libraries under `PublishAot` on the platform where it ran.
```bash
bash tests/aot-smoke/run.sh          # net10.0
bash tests/aot-smoke/run.sh net8.0   # the transitional net8.0 target
```

### Cedar CLI validation
CI builds `examples/Oproto.Cedar.Examples`, merges the files that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar` with the hand-written owner fixture in `tests/fixtures/cedar/identity` using `cedar-merge merge --cedar-validate`, and validates the merged policies with the Cedar CLI. The CLI is installed through cargo at the pinned version (`CEDAR_CLI_VERSION` in the test workflow):
```bash
cargo install cedar-policy-cli --version "=<pinned version>" --locked
bash tests/fixtures/cedar/validate.sh
```

### Merge tool
`Oproto.Cedar.Merge` (library) and `Oproto.Cedar.Merge.Tool` (command `cedar-merge`, `PackAsTool`) have no `await`, no reflection-based serialization (own JSON tree and writer on `JsonDocument`) and no argument-parsing package: the parser is hand written so that a usage error exits with 2. `Program.Run(args, output, error)` returns the exit code. Every public member needs an XML doc comment (`CS1591` fails `-warnaserror`).
```bash
dotnet run --project Oproto.Cedar.Merge.Tool -- merge --input fragments --output-dir merged
dotnet test Oproto.Cedar.Merge.UnitTests
dotnet test Oproto.Cedar.Merge.Tool.UnitTests
```
The end-to-end tool test runs the real Cedar CLI and reports as skipped when `cedar` is not on `PATH` (`PATH=$HOME/.cargo/bin:$PATH`). Fake-binary tests skip on Windows. See `docs/merge/` for the reference.

## Async Conventions
- **ConfigureAwait(false)**: All `await` calls in library projects MUST use `.ConfigureAwait(false)`.
  - Applies to: `Oproto.Cedar/`, `Oproto.Cedar.Merge/`, `Oproto.Cedar.Merge.Tool/`, `Oproto.Cedar.Merge.Cdk/`, `Oproto.Cedar.Merge.Lambda/`, `Oproto.Cedar.Build/`
  - Does NOT apply to: test projects, example projects, or the source generator (which runs at compile time, not async)
