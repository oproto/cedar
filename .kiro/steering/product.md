# Product Overview

Oproto.Cedar lets .NET code be the source of truth for Cedar schema and policies, primarily for Amazon Verified Permissions.

## How it is meant to work

- Multiple repositories, each with its own codebase, emit partial Cedar schema fragments and policy bundles at build time through a source generator.
- The generator is AOT and trimmer safe, so it works for AWS Lambda. `tests/aot-smoke` publishes `Oproto.Cedar` and `Oproto.Cedar.Merge` with `PublishAot` in CI. The `cedar-merge` tool is a regular .NET tool and is not claimed to be AOT compatible.
- A central merge tool picks the fragments up in CI/CD, merges them and validates the result.
- Export only. Deploying or pushing to Verified Permissions is not part of this phase.
- Unlike the open-api project, it is not for tagging API entry points.

## Status

Pre-release, design in progress. Nothing is published to NuGet. The schema side, actions and policies are implemented: attributes and builder types declare them, and a source generator emits a Cedar JSON schema fragment, a file of external references and a policy manifest. Actions are written into the schema, and policies are raw Cedar text or a typed form that the generator translates. The merge library and the `cedar-merge` tool are implemented: they combine the fragments of several projects, resolve references and stubs, merge policies, check the Verified Permissions limits and optionally run the Cedar CLI. The CDK construct and the Lambda function are not implemented. `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` are placeholder projects that are not packed or published. The packages that ship are `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool`. The check for an unconstrained policy template is left to the Cedar CLI and Verified Permissions.

## Target Users

.NET teams that run Amazon Verified Permissions and want the schema and policies their code depends on to be defined in that code.

## Deferred

Runtime `IsAuthorized` and entity-payload support is deferred. See [docs/ROADMAP.md](../../docs/ROADMAP.md).
