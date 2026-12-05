# Contributing to Oproto.Cedar

Thank you for your interest in contributing to Oproto.Cedar. This document describes how to set up the repository, the development workflow and the release process.

The project is pre-release and the design is in progress. Please open an issue to discuss a change before starting larger work.

## Table of Contents

- [Getting Started](#getting-started)
- [Development Workflow](#development-workflow)
- [Coding Standards](#coding-standards)
- [Testing Guidelines](#testing-guidelines)
- [Release Process](#release-process)

## Getting Started

### Prerequisites

- **.NET 10 SDK**
  - Download from [dotnet.microsoft.com](https://dotnet.microsoft.com/download)
  - Verify installation: `dotnet --version`
- **.NET 8 runtime** (or SDK)
  - `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool` also target `net8.0`, a transitional target that is removed when .NET 8 is no longer supported in AWS Lambda. Their unit tests run on both frameworks, so the .NET 8 runtime is needed to run the `net8.0` runs. Check with `dotnet --list-runtimes`.
  - Do not use an API that exists only on .NET 9 or later in these projects without a conditional compile.
- **Git**
  - Verify installation: `git --version`
- **Rust and cargo** (optional)
  - Only needed to run the Cedar CLI locally, which CI uses to validate the schema that the generator emits (`tests/fixtures/cedar/validate.sh`, which also needs `jq` and the .NET SDK).
  - Install the pinned version with `cargo install cedar-policy-cli --version "=<version>" --locked`. The pinned version is `CEDAR_CLI_VERSION` in `.github/workflows/test.yml`.
- **IDE** (recommended): Visual Studio, JetBrains Rider or Visual Studio Code with the C# extension

### Setup Instructions

1. **Clone the repository**
   ```bash
   git clone https://github.com/oproto/cedar.git
   cd cedar
   ```
2. **Restore dependencies**
   ```bash
   dotnet restore
   ```
3. **Build the solution**
   ```bash
   dotnet build
   ```
4. **Run the tests**
   ```bash
   dotnet test
   ```

### Building the Project

```bash
# Build in Debug configuration (default)
dotnet build

# Build in Release configuration
dotnet build --configuration Release

# Build one project
dotnet build Oproto.Cedar/Oproto.Cedar.csproj
```

The three packable projects (`Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool`) use `GeneratePackageOnBuild`, so CI builds with `/maxcpucount:1`. `dotnet pack` needs a Release build first:

```bash
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

The source generator is cached in memory by the build server. After changing it, run `dotnet build-server shutdown` before building again.

### Running Tests

```bash
# Run every test project of the solution
dotnet test

# Run one test project
dotnet test Oproto.Cedar.UnitTests
```

The unit tests of `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool` run on `net8.0` and `net10.0` (`dotnet test` runs both, and `dotnet test Oproto.Cedar.UnitTests -f net8.0` runs one framework of one project). `Oproto.Cedar.IntegrationTests` packs `Oproto.Cedar` and builds small sample projects against it to test the build task (about 25 seconds). `tools/docs-validate.Tests` is not part of the solution. Run it with `dotnet test tools/docs-validate.Tests -c Release`.

## Development Workflow

### Branching Strategy

We follow a Git Flow-inspired branching model:

**Main Branches**:
- `main` - Production-ready code, protected branch
- `develop` - Integration branch for features, protected branch

**Supporting Branches**:
- `feature/*` - New features (e.g., `feature/add-merge-validation`)
- `bugfix/*` - Bug fixes for develop (e.g., `bugfix/fix-merge-ordering`)
- `hotfix/*` - Critical fixes for production (e.g., `hotfix/fix-null-reference`)

**Branch Workflow**:

1. **For new features**:
   ```bash
   # Create feature branch from develop
   git checkout develop
   git pull origin develop
   git checkout -b feature/your-feature-name
   ```

2. **For bug fixes**:
   ```bash
   # Create bugfix branch from develop
   git checkout develop
   git pull origin develop
   git checkout -b bugfix/your-bugfix-name
   ```

3. **For hotfixes**:
   ```bash
   # Create hotfix branch from main
   git checkout main
   git pull origin main
   git checkout -b hotfix/your-hotfix-name
   ```

### Commit Message Guidelines

Write clear, descriptive commit messages that explain what changed and why:

**Format**:
- Use present tense ("Add feature" not "Added feature")
- Use imperative mood ("Move cursor to..." not "Moves cursor to...")
- First line should be 50 characters or less
- Add a blank line before the detailed description
- Reference issues and pull requests when relevant

**Commit message structure**:
```
<type>: <subject>

<body>

<footer>
```

**Types**:
- `feat`: New feature
- `fix`: Bug fix
- `docs`: Documentation changes
- `test`: Adding or updating tests
- `refactor`: Code refactoring
- `perf`: Performance improvements
- `chore`: Maintenance tasks

### Pull Request Process

1. **Create your branch** from `develop` (or `main` for hotfixes)
2. **Make your changes**:
   - Write clean, well-documented code
   - Follow the coding standards (see below)
   - Add or update tests as needed
   - Update documentation if needed
3. **Update the CHANGELOG**: add your changes to the `[Unreleased]` section in `CHANGELOG.md`
4. **Commit your changes**:
   ```bash
   git add .
   git commit -m "feat: describe the change"
   ```
5. **Push to your fork**:
   ```bash
   git push origin feature/your-feature-name
   ```
6. **Create a Pull Request** and fill in the PR template.
7. **Address review feedback**: respond to comments, push additional commits and request re-review when ready.
8. **Merge requirements**:
   - At least 1 approving review
   - All CI checks must pass
   - Conversations must be resolved
   - Branch must be up to date with the target branch

### Changelog Update Requirements

**Every PR must update CHANGELOG.md** unless it is a trivial change (typo fix, etc.).

Follow [Keep a Changelog](https://keepachangelog.com/) conventions with these sections under `## [Unreleased]`:

- **Added**: New features
- **Changed**: Changes in existing functionality
- **Deprecated**: Soon-to-be removed features
- **Removed**: Removed features
- **Fixed**: Bug fixes
- **Security**: Security vulnerability fixes

To skip changelog validation (for trivial changes), add the `skip-changelog` label to your PR.

### Documentation validation

If your change touches `docs/**`, `README.md`, `PACKAGE_README.md`, `.kiro/steering/**`, or the public API or generator output that the documentation shows, run this before opening the PR (about 40 seconds):

```bash
dotnet run --project tools/docs-validate -c Release -- all
```

- It compiles the C# snippets in the documentation, checks for removed API patterns and checks internal links.
- Known failures are recorded in `tools/docs-validate/allowlist/*.json`. Do not edit these files by hand and do not add keys to them.
- Use `skip` on a fence only for deliberately wrong examples, abridged generated listings and pseudo-code. Fix every other failing snippet.
- If a snippet fails because of a library bug, file an issue and mention it in the PR instead of rewriting the snippet.

See [tools/docs-validate/README.md](tools/docs-validate/README.md) for the tool and [.kiro/steering/documentation.md](.kiro/steering/documentation.md) for the documentation rules.

## Coding Standards

### C# Conventions

Follow standard C# coding conventions and .NET best practices:

- `PascalCase` for classes, methods, properties, and public fields
- `camelCase` for local variables and parameters
- `_camelCase` for private fields
- `IPascalCase` for interfaces
- Use meaningful, descriptive names and keep methods small and focused
- Use nullable reference types (`string?` for nullable strings)
- Add XML documentation comments for public APIs

### Code Formatting

- **Indentation**: 4 spaces (no tabs)
- **Line length**: Aim for 120 characters or less
- **Braces**: Follow the existing code

Follow the existing code style in the project.

### ConfigureAwait(false)

Every `await` in the library projects must use `.ConfigureAwait(false)`. This prevents deadlocks when the library is consumed from environments with a SynchronizationContext.

- Applies to: `Oproto.Cedar`, `Oproto.Cedar.Merge`, `Oproto.Cedar.Merge.Tool`, `Oproto.Cedar.Merge.Cdk`, `Oproto.Cedar.Merge.Lambda` and `Oproto.Cedar.Build`
- Does not apply to: test projects, example projects or the source generator (it runs at compile time)

### AOT and Trimmer Compatibility

The libraries are AOT and trimmer compatible because AWS Lambda is a target. When contributing:

- Avoid reflection where possible
- Use source generators instead of runtime code generation
- Keep `IsAotCompatible` and `EnableTrimAnalyzer` warnings at zero
- Mark types with `[DynamicallyAccessedMembers]` if needed

CI publishes `tests/aot-smoke` with `PublishAot` on `ubuntu-latest` (job `AOT Smoke Test`). The project uses `Oproto.Cedar` with its generated fragment and `Oproto.Cedar.Merge`, and a trim or AOT warning in either library fails the publish. Run it locally with `bash tests/aot-smoke/run.sh`, and with `bash tests/aot-smoke/run.sh net8.0` for the transitional `net8.0` target. It needs the native toolchain of your platform (Xcode command line tools on macOS, `clang` and `zlib1g-dev` on Ubuntu). `Oproto.Cedar.Merge.Tool` is a regular .NET tool and is not covered.

## Testing Guidelines

- Tests use [xunit](https://xunit.net/) with [AwesomeAssertions](https://awesomeassertions.org/).
- Each library project has a test project named `<Project>.UnitTests`, for example `Oproto.Cedar.UnitTests`.
- Coverage is collected with coverlet (`dotnet test --collect:"XPlat Code Coverage"`). Focus on critical paths rather than the percentage.
- CI also runs a Cedar validation job that builds `examples/Oproto.Cedar.Examples` and validates the schema that the generator emits with the Cedar CLI, merged by the merge tool with hand-written owner fixtures in `tests/fixtures/cedar/identity`. Run it locally with `bash tests/fixtures/cedar/validate.sh`.

## Release Process

- The project follows [Semantic Versioning 2.0.0](https://semver.org/): `MAJOR.MINOR.PATCH[-PRERELEASE]`.
- Pushing a tag `vMAJOR.MINOR.PATCH[-prerelease]` triggers `release.yml`.
- A `CHANGELOG.md` entry is required for stable releases only.
- Packages are published through NuGet Trusted Publishing. No NuGet or GitHub setup exists yet.

See `.github/CI_CD_GUIDE.md` and `.github/MANUAL_SETUP_REQUIRED.md` for the workflows and the manual setup steps.

## Questions or Issues?

- Check existing [GitHub Issues](https://github.com/oproto/cedar/issues)
- Create a new issue with details
- Join discussions in pull requests

Thank you for contributing to Oproto.Cedar.
