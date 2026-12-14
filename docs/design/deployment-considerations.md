---
title: "Deployment Considerations"
category: "reference"
order: 82
keywords: ["deployment", "rollback", "independent deploys", "policy store", "put-schema", "reconciler", "stamp", "backward compatible", "expand and contract"]
---
[Documentation](../README.md) > [Design Decisions](README.md) > Deployment Considerations
# Deployment Considerations
Oproto.Cedar exports and merges. It does not deploy anything to Amazon Verified Permissions, and this page does not change that. It records what to think about when several services that deploy and roll back independently share one policy store, and what the libraries might offer later. Nothing under "A possible pattern" or "What the library could provide" exists. Statements about Verified Permissions come from its API documentation and from the manual runs recorded in [Verify with Verified Permissions](../merge/verify-with-verified-permissions.md).
## The problem
One policy store has one schema and one set of policies. Each service that references Oproto.Cedar contributes part of both, and the merge tool combines the fragments it is given into one result. The tool does not know which version of each service is running, and it does not decide who writes to the store or when. With independent deploys and rollbacks, three questions matter:
- Which version of each service's fragments belongs in the merge?
- What happens when two merges are applied at the same time?
- What happens when a service rolls back to a version that needs something a newer version removed?
## What Verified Permissions constrains
- **The schema is written as a whole.** [`PutSchema`](https://docs.aws.amazon.com/verifiedpermissions/latest/apireference/API_PutSchema.html) creates or replaces the schema of a store. A service cannot deploy a part of it, and two writers that work from different merges can overwrite each other's changes.
- **A schema change does not re-check existing policies.** The `PutSchema` documentation says that existing policies and templates are not re-evaluated against the changed schema. Only policies created or updated afterwards are checked. Cedar [ignores a policy that errors during evaluation](https://docs.cedarpolicy.com/policies/syntax-datatypes.html), so a `forbid` that reads an attribute removed from the schema stops forbidding, and nothing reports it.
- **Policies are addressed one by one.** A policy name is unique in its store, has at most 150 characters from `a-zA-Z0-9-/_`, and can be used in place of the policy ID with the prefix `name/`. A manual run confirmed that creating a policy needs that prefix as well.
- **Updates of a static policy are limited.** [`UpdatePolicy`](https://docs.aws.amazon.com/verifiedpermissions/latest/apireference/API_UpdatePolicy.html) can change the action and the conditions of a static policy. It cannot change the effect, the principal or the resource. A policy whose scope changes has to be deleted and created again, and there is a gap between the two calls.
- **Changes are eventually consistent.** The documentation says a change can take a few seconds to become visible. A policy created right after a schema write may need a retry.
- **Quotas.** The default quotas include a schema of 100,000 bytes, 100 namespaces per schema, 40 policy templates per store, a policy of 10,000 bytes, and 10 requests per second per store for each of `CreatePolicy`, `CreatePolicyTemplate` and `DeletePolicy`. Some can be raised on request. [Profiles and Limits](../merge/profiles.md) lists what the merge tool checks.
- **No history.** The API reference has operations to read the current schema and to list policies. We found none that lists earlier schema versions or restores a store to an earlier state. Rolling a store back means applying an earlier merged output again.
- **Aliases.** A policy store alias is an alternative identifier that API operations accept in place of the store ID. Whether an alias can be moved from one store to another in one step has not been checked, so building a new store and switching to it is unverified.
## Backward compatibility stays with the application teams
The merge tool does not manage versions that overlap. During a rolling deploy or a rollback window, two versions of one service are live against the same store. Keeping that safe is the same practice as for database changes: release in small steps that are backward compatible, add before you use, and remove only after no running version needs the item.
- Add a new attribute, type or action in one release. Start using it in a later release. Remove the old one in a release after that.
- Do not retype an attribute in place. Add a new one, move the callers, then remove the old one.
- Two sources cannot define the same type differently, and a source name can appear only once in a merge. The pipeline therefore picks one version of each service for each merge. That should be the newest version still inside the rollout window, and it is only safe when that version contains everything the older running versions use.
- A policy is a shared behavior switch, not a versioned change. A new `permit` can be added early. A new `forbid` applies to every running version at once. If versions have to behave differently, make the policy depend on something the request carries, such as a context attribute, as with a feature flag.
- Check the whole policy set against the schema before it is written. `cedar-merge --cedar-validate` does this for the merged result. Policies that exist in the store but are not part of the merge are not covered, and the service does not check them either.
## A possible pattern
This has not been built or run. It keeps two kinds of data apart: what a build declares, which never changes, and which build is current for a store, which does.
- **A stamp for each build.** The build task writes three files to `bin/cedar`. They are build outputs and not part of a published binary, including a Native AOT one, so a pipeline reads them in the build workspace and needs no lookup at run time. The output is deterministic, so a hash of the three files makes a good stamp: two builds that declare the same thing get the same stamp. Build identity, such as the service version and the commit, belongs in a small separate file next to them and not in the generated files, so those do not change with every build.
- **A layout that never overwrites.** Each stamp is written once. A small pointer per store and service names the stamp that is deployed there.
```text
fragments/<service>/<stamp>/<Assembly>.cedarschema.json
fragments/<service>/<stamp>/<Assembly>.cedarexternals.json
fragments/<service>/<stamp>/<Assembly>.cedarpolicies.json
fragments/<service>/<stamp>/build.json
stores/<store>/<service>/current        names the stamp that is deployed to that store
```
- **Pointers move with deployments.** Deployment tooling moves the pointer of a store when it deploys a service there. A roll forward or back is a pointer move. Whether a system has one store per environment or several per environment, for example one per region or isolation unit, changes where the pointers live and not the pattern.
- **A reconciler per store.** It reads the pointers, merges the stamps they name, validates the result and applies it. It runs one at a time for a store, because the schema is written as a whole. It can run again at any time, because it compares the merged result with the store and changes only the difference.
- **Apply order.** Schema additions first. Then policies by name: create the new ones, update those whose action or conditions changed, delete and create those whose scope changed. Deletions last. Stay below the request limits and retry validation errors that follow a schema write.
- **Rollback of the store.** Keep each applied merged output and its report. Applying an earlier one again restores that state.
- **Names that show ownership.** Policy names allow `/`, so a name such as `<service>/<policy>` would let a reconciler delete only the policies a service owns, and a collision between two services would be visible. Today policy names are global and carry no prefix.
## What the library could provide
These are candidates. None is decided or built. Anything that calls AWS or decides when to apply stays with the deployment tooling, so the libraries keep no AWS dependency.
- **A bundle command.** Turn a `bin/cedar` folder into a stamped bundle with a content hash, without uploading it.
- **A plan.** From the merged policy manifest and a listing of a store, list the creates, updates, deletes and replacements by name, in apply order.
- **A compatibility check.** Compare a candidate fragment with an earlier merged result and report additive and breaking changes. Compatibility stays the responsibility of the teams, so this would be a safety net and not a requirement.
- **A name prefix.** An option that prefixes policy names with the name of their source.
## Not verified
- Moving a policy store alias from one store to another in one step.
- How AWS CloudFormation and the AWS CDK handle the `name/` prefix of a policy name, and what they do when the scope of a policy changes.
- Whether Verified Permissions checks the context and entities of a request against the schema. That decides what happens when a service sends data that the deployed schema does not have yet.
- Everything under "A possible pattern". It has not been built or run.
## See also
- [Design Decisions](README.md)
- [Merge Tool](../merge/README.md)
- [Verify with Verified Permissions](../merge/verify-with-verified-permissions.md)
- [Profiles and Limits](../merge/profiles.md)
- [Roadmap](../ROADMAP.md)
