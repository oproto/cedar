# GitHub Workflows and Configuration

This directory contains the CI/CD workflows and configuration for the Oproto.Cedar project.

Nothing described here is configured on GitHub or NuGet yet. See [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md).

## Workflows

### Automated Workflows

- **`build.yml`** - Build validation across multiple platforms (Linux, Windows, macOS). The workflows that build or test install .NET 8 and .NET 10, because the libraries and the tool also target `net8.0` (transitional)
- **`test.yml`** - Unit tests with code coverage artifacts, and Cedar validation with the Cedar CLI
- **`release.yml`** - Automated package building, GitHub release creation and NuGet publishing
- **`pr-validation.yml`** - Comprehensive PR validation including changelog checks
- **`failure-notification.yml`** - Automatic issue creation for workflow failures
- **`docs-validation.yml`** - Compiles the C# snippets in the documentation, checks for banned API patterns and checks internal links

### Manual Configuration Required

**Branch protection rules**, the `production` environment, the `NUGET_USER` variable and the NuGet.org trusted publishing policies must be configured by hand.
See [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md) and [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md).

## Setup Checklist

- [x] Build workflow written
- [x] Test workflow written (unit tests and Cedar validation)
- [x] Release workflow written
- [x] PR validation workflow written
- [x] Failure notification workflow written
- [x] Docs validation workflow written
- [x] Dependabot configuration written
- [ ] **Branch protection rules configured** (requires manual setup)
- [ ] **NuGet trusted publishing configured** (requires manual setup)
- [ ] Status badges added to README (optional)

## Documentation

- [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md) - Manual configuration steps
- [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md) - Step-by-step guide for configuring branch protection
- [CI_CD_GUIDE.md](./CI_CD_GUIDE.md) - How the pipeline is built and run

## Workflow Triggers

### Build Workflow
- Push to `main`, `develop`, `release/**` or `hotfix/**`
- Pull requests to the same branches
- Called by other workflows
- Manual dispatch

### Test Workflow
- Push to `main`, `develop`, `release/**` or `hotfix/**`
- Pull requests to the same branches
- Called by the PR validation workflow
- Manual dispatch

### Release Workflow
- Push of version tags matching `v*.*.*` (for example `v1.0.0`, `v1.2.3-beta.1`)

### PR Validation Workflow
- Pull request opened, synchronized, or reopened
- Targets `main`, `develop`, `release/**` or `hotfix/**`

### Docs Validation Workflow
- Pull requests to `main`, `develop`, `release/**` or `hotfix/**` that change `docs/**`, `README.md`, `PACKAGE_README.md`, `.kiro/steering/**`, `tools/docs-validate/**`, `tools/docs-validate.Tests/**`, this workflow, `Directory.Build.props`, `Directory.Packages.props` or any `Oproto.Cedar*` library project folder (not the `*.UnitTests` projects)
- Manual dispatch
- Not called by the PR validation workflow

### Failure Notification Workflow
- A run of the `Build`, `Tests` or `Release` workflow completes on `main` or `develop`

## Status Checks

The job names in the workflows produce these check names:

**Build** (`build.yml`):
- `Build (ubuntu-latest)`
- `Build (windows-latest)`
- `Build (macos-latest)`

**Tests** (`test.yml`):
- `Unit Tests (ubuntu-latest)`
- `Unit Tests (windows-latest)`
- `Unit Tests (macos-latest)`
- `Cedar Validation`
- `AOT Smoke Test` (not in the list of required checks)

**PR Validation** (`pr-validation.yml`):
- `Validate PR`

`pr-validation.yml` also calls `build.yml` and `test.yml`. GitHub names the checks of a called workflow `<calling job name> / <job name>`, so a pull request shows those checks twice, once under each name. Confirm the exact names on the first pull request before adding them to branch protection.

## Unit Tests

The `unit-tests` job in `test.yml` runs on `ubuntu-latest`, `windows-latest` and `macos-latest`. It builds the solution in Release and then runs `dotnet test --no-build` once per test project.

- **Selection:** every project of `Oproto.Cedar.sln` whose file name ends in `Tests.csproj`. A new test project is picked up automatically. There is no `Category` filter.
- **Results:** one trx file per project (`<project name>.trx`) in the `unit-test-results-<os>` artifact. The step runs every project even if one fails, then fails at the end. `test-summary` adds up all trx files.
- **Coverage:** the step does not pass `--collect` or `coverlet.runsettings`. The `unit-coverage-<os>` artifact is still uploaded and stays empty until coverage collection is switched back on.

## Cedar Validation

The `cedar-validation` job in `test.yml` runs on `ubuntu-latest`.

- **What it checks:** `tests/fixtures/cedar/validate.sh` builds `examples/Oproto.Cedar.Examples`, reads the schema fragment and the externals file that the `Oproto.Cedar` build task wrote to `examples/Oproto.Cedar.Examples/bin/cedar`, merges it with the hand-written owner fixtures in `tests/fixtures/cedar/identity` using the merge tool (`cedar-merge merge --cedar-validate`) and validates the generated policies against the merged schema. Two negative checks must fail with the expected exit codes.
- **CLI version:** `CEDAR_CLI_VERSION` in the job's `env` pins the `cedar-policy-cli` crate. The job builds it with `cargo install --locked` and caches `~/.cargo/bin/cedar` under a key that includes the version. Changing the pin changes the key.
- **Status check:** the check is named `Cedar Validation`.

## AOT Smoke Test

The `aot-smoke` job in `test.yml` runs on `ubuntu-latest`.

- **What it checks:** `tests/aot-smoke/run.sh` publishes `tests/aot-smoke` with `PublishAot=true`, runs the native binary and checks its output and exit code. The project uses `Oproto.Cedar` (with its generator output) and `Oproto.Cedar.Merge`. A trim or AOT warning in the project or in either library is an error. `Oproto.Cedar.Merge.Tool` is a regular .NET tool and is not covered.
- **Frameworks:** it runs `run.sh` for `net10.0` and `run.sh net8.0` for the transitional `net8.0` target.
- **Toolchain:** the job installs `clang` and `zlib1g-dev` with `apt-get`, which native AOT needs on Linux.
- **Status check:** the check is named `AOT Smoke Test`. It is not in the required status checks of `.github/BRANCH_PROTECTION_SETUP.md` and `.github/BRANCH_PROTECTION_QUICK_REFERENCE.md`. Add it there only after it has passed on the first pull requests. Until then a failure still shows on the pull request.

## Docs Validation

`docs-validation.yml` runs `tools/docs-validate` on one `ubuntu-latest` job. See [tools/docs-validate/README.md](../tools/docs-validate/README.md).

- **Checks:** `snippets` (every `csharp` fence is compiled against the repository's current library and source generator, `json` fences are syntax-checked), `banned` (removed or incorrect API patterns in fences) and `links` (internal files and anchors, with lychee).
- **Ratchet:** failures that exist today are listed in `tools/docs-validate/allowlist/*.json`. Only a new failure fails the run. CI never writes those files; they are regenerated locally with `--update-allowlist`.
- **External links:** a separate step with `continue-on-error: true` reports broken URLs without failing the run.
- **Artifact:** `docs-validation-results` holds the JSON results of the run (`tools/docs-validate/out/`).
- **Status check:** the job is named `Docs Validation`. Do not add it to the branch protection rules as a required check. The workflow is path-filtered, and GitHub leaves a required check pending forever on pull requests that do not touch those paths.

## Release Process

1. Update CHANGELOG.md with version changes
2. Commit changelog updates
3. Create and push version tag: `git tag v1.0.0 && git push origin v1.0.0`
4. Release workflow automatically:
   - Validates the tag format and, for stable versions, the CHANGELOG.md entry
   - Builds and packs `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool` (the placeholder projects `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are not packed)
   - Fails if any `Oproto.Cedar*` dependency of a package has a version other than the release version
   - Creates the GitHub Release with the packages attached
   - Publishes the packages to NuGet.org with trusted publishing, in the `production` environment

## Troubleshooting

### Workflows Not Running
- Check that workflows are enabled in repository settings
- Verify trigger conditions match your branch/tag names
- Check workflow run history for errors

### Status Checks Not Appearing
- Workflows must run at least once before status checks appear
- Create a test PR to trigger workflows
- Wait for completion, then check branch protection settings

### Test Failures
- Review workflow logs for detailed error messages
- For a `Cedar Validation` failure, run the `cedar validate` command from the job log locally with the same CLI version

## Support

For issues with workflows or CI/CD setup:
1. Check the troubleshooting sections in workflow documentation
2. Review GitHub Actions logs for detailed error messages
3. Create an issue in the repository with workflow run links
