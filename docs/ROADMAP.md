---
title: "Roadmap"
category: "reference"
order: 90
keywords: ["roadmap", "deferred", "runtime", "verified permissions"]
---

[Documentation](README.md) > Roadmap

# Roadmap

Ideas and deferred work. Nothing here is committed or scheduled.

## Deferred

- **Runtime support**: runtime `IsAuthorized` and entity-payload support is deferred.

- **Typed policy expressions**: `decimal`, `datetime`, `duration` and `ipaddr` operands, string methods, `action in [...]` and action groups. Today these are written as raw Cedar text.
- **Action hierarchies**: groups declared on the child, as `MemberOf` is for entities.
- **Policies linked to a template** and the Verified Permissions check for a template with an unconstrained principal or resource. The merge tool checks the size and count limits only, see [Profiles and Limits](merge/profiles.md).

## Ideas

- A future package, possibly named `Oproto.VerifiedPermissions` or `FluentVerifiedPermissions`, could wrap the Cedar library and the Verified Permissions client.

## Not in this phase

- Deploying or pushing schema and policies to Amazon Verified Permissions. This phase only exports schema and policy fragments and merges them at the system-wide level in CI/CD.
