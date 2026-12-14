---
title: "Roadmap"
category: "reference"
order: 90
keywords: ["roadmap", "deferred", "runtime", "verified permissions"]
---

[Documentation](README.md) > Roadmap

# Roadmap

Ideas and deferred work. Nothing here is committed or scheduled, except that the first section lists what the maintainers want next.

## Wanted soon

The maintainers plan to run the merge in their own CI/CD pipelines, so these two are wanted soon. Neither has a design yet.

- **A Lambda wrapper for the merge tool**: a Lambda function that runs the merge, for pipelines that cannot install the `cedar-merge` tool. The placeholder project `Oproto.Cedar.Merge.Lambda` is where it would live.
- **An AWS CDK construct for the merge**: a construct that runs the merge in AWS. The placeholder project `Oproto.Cedar.Merge.Cdk` is where it would live.

Both projects are in the solution as placeholders. They are not packed or published until they are implemented.

## Deferred

- **Runtime support**: runtime `IsAuthorized` and entity-payload support is deferred.

- **Typed policy expressions**: `decimal`, `datetime`, `duration` and `ipaddr` operands, string methods and action groups. Today these are written as raw Cedar text.
- **Action hierarchies**: groups declared on the child, as `MemberOf` is for entities.
- **Policies linked to a template** and the Verified Permissions check for a template with an unconstrained principal or resource. The merge tool checks the size and count limits only, see [Profiles and Limits](merge/profiles.md).

## Ideas

- A future package, possibly named `Oproto.VerifiedPermissions` or `FluentVerifiedPermissions`, could wrap the Cedar library and the Verified Permissions client.

## Not in this phase

- Deploying or pushing schema and policies to Amazon Verified Permissions. This phase only exports schema and policy fragments and merges them at the system-wide level in CI/CD. [Deployment Considerations](design/deployment-considerations.md) records what to think about when independently deployed services share a policy store.
