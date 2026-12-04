# Technology Stack

## Framework & Runtime
- **.NET 10 SDK**, target framework `net10.0`
- **C# 14** (`LangVersion` 14.0) with nullable reference types enabled
- `Oproto.Cedar.SourceGenerator` and `Oproto.Cedar.Build` target `netstandard2.0`
- **AOT and trimmer compatible**: `IsAotCompatible`, `IsTrimmable` and `EnableTrimAnalyzer` are set in `Directory.Build.props`. AWS Lambda is a target.
- **AOT is checked** for `Oproto.Cedar` (with its generator output) and `Oproto.Cedar.Merge` by `tests/aot-smoke`, which is published with `PublishAot` and run. `Oproto.Cedar.Merge.Tool` is a regular .NET tool and is not covered.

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
The `Oproto.Cedar.Build` task is bundled into the `Oproto.Cedar` package (`build/Oproto.Cedar.targets`, `build/Oproto.Cedar.Build.dll`). After every build of a project with Cedar types it writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json`, and `<AssemblyName>.cedarpolicies.json` when the project has policies, to `bin/cedar/` (`GenerateCedarFragment`, `CedarFragmentOutputDirectory`). `Oproto.Cedar.IntegrationTests` packs `Oproto.Cedar`, builds small sample projects offline against the local `.nupkg` and checks the output (about 30 seconds):
```bash
dotnet test Oproto.Cedar.IntegrationTests
```

### Native AOT smoke test
`tests/aot-smoke` is a console project outside `Oproto.Cedar.sln`, so the normal build needs no native toolchain. It references `Oproto.Cedar` and `Oproto.Cedar.Merge`, declares entities, an action and a typed policy, merges the generated fragment with an owner fragment in memory and prints `AOT smoke test PASS`. A trim or AOT warning is an error. CI runs it on `ubuntu-latest` (job `AOT Smoke Test`, after `apt-get install clang zlib1g-dev`). It is not a required status check. It verifies the libraries under `PublishAot` on the platform where it ran.
```bash
bash tests/aot-smoke/run.sh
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
