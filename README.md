# Oproto.Cedar

[![Build](https://github.com/oproto/cedar/actions/workflows/build.yml/badge.svg)](https://github.com/oproto/cedar/actions/workflows/build.yml)
[![Tests](https://github.com/oproto/cedar/actions/workflows/test.yml/badge.svg)](https://github.com/oproto/cedar/actions/workflows/test.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Sponsor](https://img.shields.io/badge/Sponsor-❤-ea4aaa)](https://github.com/sponsors/dguisinger)

Oproto.Cedar lets .NET code be the source of truth for [Cedar](https://www.cedarpolicy.com/) schema and policies, primarily for Amazon Verified Permissions. Instead of maintaining schema and policy files by hand, each repository describes in code the entities and policies it needs to reference in Verified Permissions.

Multiple repositories, each with its own codebase, each emit partial schema fragments and policy bundles at build time through a source generator that is AOT and trimmer safe, so it works for AWS Lambda. A central merge tool picks the fragments up, merges them and validates the result in CI/CD. Oproto.Cedar exports and merges only. It does not deploy or push anything to Verified Permissions in this phase.

Unlike the open-api project from the same maintainers, it is not for tagging API entry points.

## Status

**Pre-release, design in progress. Nothing is published to NuGet yet.**

The schema side works: attributes declare Cedar entity types, and a source generator emits a Cedar JSON schema fragment and a file of external references at build time. The fragment is validated with the Cedar CLI in CI. Actions, policies, the merge tool and the other items in [Design Decisions](docs/design/README.md) are not implemented. See the [roadmap](docs/ROADMAP.md) for deferred work.

## Projects

The projects marked "Placeholder." have no design yet.

| Project | Packaged | Description |
|---------|----------|-------------|
| `Oproto.Cedar` | Yes | Core library with the attributes that declare Cedar schema (`CedarNamespace`, `CedarEntity`, `CedarAttribute`, `CedarEnum`, `CedarRecord`, `CedarExternal`). |
| `Oproto.Cedar.SourceGenerator` | Inside `Oproto.Cedar` | Roslyn incremental source generator that emits the Cedar schema fragment and the external references at build time, and reports `CEDAR001` to `CEDAR007`. |
| `Oproto.Cedar.Build` | Inside `Oproto.Cedar` | MSBuild task that writes `<AssemblyName>.cedarschema.json` and `<AssemblyName>.cedarexternals.json` to `bin/cedar` after every build. |
| `Oproto.Cedar.Merge` | Yes | Library for merging fragments from several repositories. Placeholder. |
| `Oproto.Cedar.Merge.Tool` | Yes | Command-line tool around the merge library. Placeholder. |
| `Oproto.Cedar.Merge.Cdk` | Yes | AWS CDK construct for running the merge in AWS. Placeholder. |
| `Oproto.Cedar.Merge.Lambda` | No | Lambda function project for running the merge. Placeholder. |

## Getting Started

Nothing is installable yet. See [Getting Started](docs/getting-started/README.md) for a first declaration. To build from source you need the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```bash
git clone https://github.com/oproto/cedar.git
cd cedar
dotnet restore
dotnet build
dotnet test
```

To produce the NuGet packages locally, build in Release first, then pack:

```bash
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

See [Getting Started](docs/getting-started/README.md) for details.

## Documentation Guide

- [Documentation hub](docs/README.md)
- [Getting Started](docs/getting-started/README.md): status, a first schema declaration, building from source and running the tests
- [Cedar Schema](docs/schema/README.md): declaring entities, type mapping, external references and diagnostics
- [Design Decisions](docs/design/README.md): what is decided, implemented and proposed
- [Roadmap](docs/ROADMAP.md): ideas and deferred work
- [Index](docs/INDEX.md)
- [Contributing](CONTRIBUTING.md)

Documentation site: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example) (placeholder).

## About

**Oproto.Cedar** is developed and maintained by [Oproto Inc](https://oproto.com), 
a company building modern SaaS solutions for small business finance and accounting.

### Links
- 🏢 **Company**: [oproto.com](https://oproto.com)
- 👨‍💻 **Developer Portal**: [oproto.io](https://oproto.io)
- 📚 **Documentation**: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example)

### Maintainer
- **Dan Guisinger** - [danguisinger.com](https://danguisinger.com)

## ❤ Support the Project

Oproto maintains this library as part of a broader open-source ecosystem for building AWS-native .NET applications. If it saves you time, please consider supporting ongoing development.

**👉 [GitHub Sponsors](https://github.com/sponsors/dguisinger)**: recurring support for long-term development.

**👉 [Buy Me a Coffee](https://buymeacoffee.com/danguisinger)**: a simple, one-time "thanks."

## Community & Support

- **Issues:** [GitHub Issues](https://github.com/oproto/cedar/issues)
- **Discussions:** [GitHub Discussions](https://github.com/oproto/cedar/discussions)
- **License:** [MIT License](LICENSE)

## Contributing

Contributions are welcome. Please see the [contributing guidelines](CONTRIBUTING.md).

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.
