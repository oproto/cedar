# Product Overview

Oproto.Cedar lets .NET code be the source of truth for Cedar schema and policies, primarily for Amazon Verified Permissions.

## How it is meant to work

- Multiple repositories, each with its own codebase, emit partial Cedar schema fragments and policy bundles at build time through a source generator.
- The generator is AOT and trimmer safe, so it works for AWS Lambda.
- A central merge tool picks the fragments up in CI/CD, merges them and validates the result.
- Export only. Deploying or pushing to Verified Permissions is not part of this phase.
- Unlike the open-api project, it is not for tagging API entry points.

## Status

Pre-release, design in progress. Nothing is published to NuGet. The schema side is implemented: attributes and a source generator that emits a Cedar JSON schema fragment and a file of external references. Actions, policies and the merge tool are not.

## Target Users

.NET teams that run Amazon Verified Permissions and want the schema and policies their code depends on to be defined in that code.

## Deferred

Runtime `IsAuthorized` and entity-payload support is deferred. See [docs/ROADMAP.md](../../docs/ROADMAP.md).
