# Native AOT smoke test

A small console project that is published with `PublishAot=true`, so a trim or native AOT problem in `Oproto.Cedar` or `Oproto.Cedar.Merge` fails a build.

It declares a few Cedar entities, an action and a typed policy, reads the `CedarFragment` constants that the generator emits, merges them with a hand-written owner fragment through `CedarMerger.Merge`, checks the result and prints `AOT smoke test PASS` with exit code 0. Any failed check prints `FAIL: ...` and exits with 1.

The project is outside `Oproto.Cedar.sln`, so `dotnet build` and `dotnet test` stay fast and need no native toolchain. It references the libraries as projects. A trim or AOT warning is an error (`TreatWarningsAsErrors`, `ILLinkTreatWarningsAsErrors`, `TrimmerSingleWarn` false).

```bash
bash tests/aot-smoke/run.sh          # net10.0
bash tests/aot-smoke/run.sh net8.0   # the transitional net8.0 target of the libraries
```
The project is for `net10.0`. `run.sh net8.0` publishes it with `-p:AotTargetFramework=net8.0`, so the libraries are compiled and published for `net8.0` (`PublishAot` is supported there). It needs the same toolchain and downloads the .NET 8 `ILCompiler` package from nuget.org. Both runs print the same `AOT smoke test PASS` line.

The script publishes for the platform of the machine, runs the native binary and checks its output. Publishing needs the native toolchain of the platform: Xcode command line tools on macOS, `clang` and `zlib1g-dev` on Ubuntu, the Visual Studio C++ build tools on Windows. CI runs both on `ubuntu-latest` (job `AOT Smoke Test` in `.github/workflows/test.yml`).

What it verifies: the library, the generator output and the merge library under `PublishAot`, on the platform where it ran. It does not cover `Oproto.Cedar.Merge.Tool`, which is a regular .NET tool.
