# Oproto.Cedar Documentation

Oproto.Cedar lets .NET code be the source of truth for Cedar schema and policies, primarily for Amazon Verified Permissions.

> **Status**: pre-release, design in progress. Nothing is published to NuGet yet. The schema side, actions and policies exist: attributes and builder types declare them, and a source generator emits a schema fragment, a manifest of policies and a file of external references. The merge library and the `cedar-merge` tool combine the fragments of several projects and check them against the Verified Permissions limits.

## Documentation Structure

- **[Getting Started](getting-started/README.md)**: status, a first schema declaration, building from source and running the tests
- **[Cedar Schema](schema/README.md)**: declaring entities, type mapping, external references and diagnostics
- **[Actions and Policies](policies/README.md)**: declaring actions, raw and typed policies, templates and the policy manifest
- **[Merge Tool](merge/README.md)**: merging the fragments of several projects, the `cedar-merge` command, profiles and limits, a CI recipe, the library and the merge diagnostics
- **[Design Decisions](design/README.md)**: working record of the design discussion
- **[Roadmap](ROADMAP.md)**: ideas and deferred work
- **[Index](INDEX.md)**: alphabetical index of the documentation
- **[Documentation Changelog](DOCUMENTATION_CHANGELOG.md)**: concept-level documentation changes

Back to the [repository README](../README.md).

## About

**Oproto.Cedar** is developed and maintained by [Oproto Inc](https://oproto.com), 
a company building modern SaaS solutions for small business finance and accounting.

### Links
- 🏢 **Company**: [oproto.com](https://oproto.com)
- 👨‍💻 **Developer Portal**: [oproto.io](https://oproto.io)
- 📚 **Documentation**: [TODO-cedar-docs-domain.example](https://TODO-cedar-docs-domain.example)

### Maintainer
- **Dan Guisinger** - [danguisinger.com](https://danguisinger.com)
