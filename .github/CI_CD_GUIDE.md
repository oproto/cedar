# CI/CD Guide

This guide explains the CI/CD setup for Oproto.Cedar.

## Overview

The pipeline builds and tests the solution on Linux, Windows and macOS, validates a Cedar schema and policy with the Cedar CLI, and validates the documentation. Nothing is configured on GitHub or NuGet yet. See [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md).

## Workflow Structure

| Workflow | File | Purpose |
|----------|------|---------|
| Build | `workflows/build.yml` | Release build on three operating systems |
| Tests | `workflows/test.yml` | Unit tests on three operating systems, Cedar validation, test summary |
| PR Validation | `workflows/pr-validation.yml` | Changelog check, calls Build and Tests, posts a summary comment |
| Docs Validation | `workflows/docs-validation.yml` | Runs `tools/docs-validate` |
| Release | `workflows/release.yml` | Packs, creates the GitHub release, publishes to NuGet.org |
| Failure Notification | `workflows/failure-notification.yml` | Opens and closes `ci-failure` issues |

All workflows that build or test install .NET 8 and .NET 10 (`8.0.x` and `10.0.x`), because `Oproto.Cedar`, `Oproto.Cedar.Merge` and the tool also target `net8.0` (transitional) and their tests run on both frameworks. The job that only publishes to NuGet.org uses .NET 10. Builds use `/maxcpucount:1`, because the packable projects pack on build and parallel builds race on the package output. The release workflow packs `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool`. `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholders that are not packed or published.

### Trigger Events

- `build.yml` and `test.yml`: push and pull requests to `main`, `develop`, `release/**` and `hotfix/**`, manual dispatch, and calls from other workflows
- `pr-validation.yml`: pull requests to the same branches
- `docs-validation.yml`: pull requests that touch documentation, the validation tool, shared build files or a library project
- `release.yml`: a pushed tag matching `v*.*.*`
- `failure-notification.yml`: completion of `Build`, `Tests` or `Release` on `main` or `develop`

## Cedar Validation

The `cedar-validation` job in `test.yml` builds the Cedar CLI and validates the schema and the policies that the source generator emits for `examples/Oproto.Cedar.Examples`.

1. `cargo install cedar-policy-cli --version "=$CEDAR_CLI_VERSION" --locked` builds the CLI. `CEDAR_CLI_VERSION` is set in the job's `env`.
2. `actions/cache` keeps `~/.cargo/bin/cedar` under the key `cedar-cli-<os>-<version>`, so the build only runs on a cache miss.
3. `actions/setup-dotnet` installs the .NET SDK, because the script builds the example.
4. `bash tests/fixtures/cedar/validate.sh` builds the example, reads the schema, the externals file and the policy manifest that the build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar`, builds the merge tool, copies the generated files and the hand-written `tests/fixtures/cedar/identity/` files into two source folders, runs `cedar-merge merge --cedar-validate` on them, extracts the policy statements of the merged manifest and checks them with `cedar validate`. It must exit 0. Three negative checks must fail as expected: the merge tool on the generated source without the identity source (exit code 1, names `Identity::Tenant`), `policies-invalid.cedar` (exit code 3) and a merged schema without the actions (exit code 3, names `readInvoice`).

The identity schema is hand-written because it belongs to the owner of the `Identity` types. The actions and the policies are generated.

To bump the CLI, change `CEDAR_CLI_VERSION`, run the command above locally with the same version, and update the pin listed in [PLACEHOLDERS.md](../PLACEHOLDERS.md) if it changes.

## AOT Smoke Test

The `aot-smoke` job in `test.yml` publishes `tests/aot-smoke` with `PublishAot=true` on `ubuntu-latest` and runs the native binary.

1. `apt-get install clang zlib1g-dev` installs the native toolchain that the publish links with.
2. `bash tests/aot-smoke/run.sh` publishes for the platform of the runner, runs the binary and checks for the line `AOT smoke test PASS` and exit code 0.
3. `bash tests/aot-smoke/run.sh net8.0` does the same for the transitional `net8.0` target of the libraries.

The project is outside `Oproto.Cedar.sln`, so the normal build needs no native toolchain. It references `Oproto.Cedar` and `Oproto.Cedar.Merge` as projects, and a trim or AOT warning in them fails the publish. The check covers the platform where it ran, Linux in CI. It does not cover `Oproto.Cedar.Merge.Tool`. The check is not listed as a required status check.

## Test Result Reporting

### Artifact Structure

Test results are uploaded as one artifact per operating system:

```
unit-test-results-ubuntu-latest/
  └── <project name>_<framework>_<timestamp>.trx   (one file per unit-test project and target framework)
unit-test-results-windows-latest/
  └── <project name>.trx
unit-test-results-macos-latest/
  └── <project name>.trx
```

### Test Summary Job

The `test-summary` job in `test.yml` runs after the unit tests and the Cedar validation, and:

1. Downloads all test result artifacts
2. Generates a summary on the GitHub Actions summary page
3. Shows platform coverage (which platforms passed or failed)
4. Builds a combined coverage report if coverage files exist (none are produced today)

### Viewing Test Results

- Open the Actions tab, click the workflow run, and read the "Test Summary" section.
- Download the artifacts for the trx files.

## Local Development

### Running Tests Locally

```bash
# Run all tests
dotnet test

# Run one unit-test project
dotnet test Oproto.Cedar.UnitTests

# Run every unit-test project, as the CI unit-tests job does (see CONTRIBUTING.md, "Running Tests")
dotnet sln Oproto.Cedar.sln list | tr -d '\r' | tr '\\' '/' \
  | grep -E 'Tests\.csproj$' \
  | xargs -n 1 dotnet test
```

### Running the Cedar validation locally

```bash
cargo install cedar-policy-cli --version "=4.15.0" --locked
bash tests/fixtures/cedar/validate.sh
```

The script needs `cedar`, `jq` and the .NET SDK. Use the version from `CEDAR_CLI_VERSION` in `test.yml`. `cargo` comes from [rustup](https://rustup.rs/).

### Prerequisites

1. **.NET 10 SDK** and the **.NET 8 runtime**: required for building and for running the tests of both target frameworks
2. **Rust toolchain (`cargo`)**: only needed to run the Cedar validation locally

## Troubleshooting

### Cedar CLI build fails or is slow

**Symptom**: the `Cedar Validation` job takes many minutes.

**Solutions**:
1. A cache miss builds the CLI from source. Later runs with the same `CEDAR_CLI_VERSION` restore the cached binary.
2. If the cached binary does not run, change the version or delete the cache entry in the repository's Actions caches.

### Cedar validation fails

**Symptom**: `cedar validate` exits non-zero.

**Solutions**:
1. Read the error in the job log. The CLI reports the policy and the unrecognised type or action.
2. Run the same command locally with the same CLI version.

### Tests Fail on Specific Platform

**Symptom**: tests pass on some platforms but fail on others.

**Solutions**:
1. Check platform-specific logs in workflow artifacts
2. Check file path handling (Windows uses backslashes)

## Best Practices

### CI/CD Configuration
1. **Keep Workflows Simple**: avoid complex bash scripts in YAML
2. **Use Artifacts**: upload important files for debugging
3. **Fail Fast Off**: set `fail-fast: false` to see all platform results
4. **Clear Naming**: use descriptive job and step names

### Maintenance
1. **Update Dependencies**: keep the .NET SDK and the pinned Cedar CLI version current
2. **Monitor Flaky Tests**: address intermittent failures promptly
3. **Update Documentation**: keep this guide current with changes

## Additional Resources

- [xUnit Documentation](https://xunit.net/)
- [Cedar documentation](https://docs.cedarpolicy.com/)
- [GitHub Actions Documentation](https://docs.github.com/en/actions)
- [.NET Testing Documentation](https://learn.microsoft.com/en-us/dotnet/core/testing/)
