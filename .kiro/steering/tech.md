# Technology Stack

## Framework & Runtime
- **.NET 10 SDK**, target framework `net10.0`
- **C# 14** (`LangVersion` 14.0) with nullable reference types enabled
- `Oproto.Cedar.SourceGenerator` and `Oproto.Cedar.Build` target `netstandard2.0`
- **AOT and trimmer compatible**: `IsAotCompatible`, `IsTrimmable` and `EnableTrimAnalyzer` are set in `Directory.Build.props`. AWS Lambda is a target.

## Build System
- **MSBuild** with **NuGet Central Package Management** (`Directory.Packages.props`)
- Version comes from `-p:Version=x.y.z`; local default is `0.0.0-dev`
- Packable projects use `GeneratePackageOnBuild`, so build in Release with `/maxcpucount:1` before `dotnet pack`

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

### Cedar CLI validation
CI builds `examples/Oproto.Cedar.Examples` and validates the schema and the policies that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar` with the Cedar CLI, with the schema merged with the hand-written owner fixture in `tests/fixtures/cedar`. The CLI is installed through cargo at the pinned version (`CEDAR_CLI_VERSION` in the test workflow):
```bash
cargo install cedar-policy-cli --version "=<pinned version>" --locked
bash tests/fixtures/cedar/validate.sh
```

## Async Conventions
- **ConfigureAwait(false)**: All `await` calls in library projects MUST use `.ConfigureAwait(false)`.
  - Applies to: `Oproto.Cedar/`, `Oproto.Cedar.Merge/`, `Oproto.Cedar.Merge.Tool/`, `Oproto.Cedar.Merge.Cdk/`, `Oproto.Cedar.Merge.Lambda/`, `Oproto.Cedar.Build/`
  - Does NOT apply to: test projects, example projects, or the source generator (which runs at compile time, not async)
