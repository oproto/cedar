---
title: "Merge Rules"
category: "merge"
order: 32
keywords: ["merge", "conflict", "dedupe", "identical", "reference", "stub", "CedarExternal", "unresolved", "policy merge", "structural equality", "CEDARM010", "CEDARM020", "CEDARM022"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Merge Rules
# Merge Rules
The merge runs in stages. A stage that reports an error stops the later stages, and all errors of that stage are reported. Warnings never stop anything.
| Stage | Rule | Codes |
|-------|------|-------|
| 1 | Load: parse, `formatVersion`, layout, `assembly` | `CEDARM001`, `CEDARM004`, `CEDARM005`, `CEDARM101` |
| 2 | Combine the schemas | `CEDARM010` |
| 3 | Resolve references | `CEDARM022` |
| 4 | Check stubs | `CEDARM020`, `CEDARM021` |
| 5 | Merge the policies | `CEDARM005`, `CEDARM011` |
| 6 | Check the target profile | `CEDARM030` to `CEDARM035` |
Discovery runs before stage 1 and can add `CEDARM002` and `CEDARM003`. See [Inputs and Source Names](inputs.md). The profile check runs only when stages 1 to 5 found no error. The optional Cedar CLI check (`CEDARM040`) runs after a successful merge.
Sources are processed in ordinal order of their name. The first source in that order owns an item, so the diagnostics and the output do not depend on the order in which the files were found.
## Combining schemas
The merge combines each source schema by namespace key, section and item name. A section is `commonTypes`, `entityTypes`, `actions` or any other member of a namespace that is an object. A namespace can be defined in several sources, and their sections are merged.
For each item name:
- The first definition wins and its source becomes the owner.
- A later definition that is **structurally equal** only adds its source to the owners. This is not a conflict.
- A later definition that differs is `CEDARM010`. The message names the first owner and the later source, and the path is `/<namespace>/<section>/<item>`.
Structural equality ignores the order of object members. Arrays compare in order. Strings, booleans and numbers compare by value. Names are not normalised, so `Tenant` and `Billing::Tenant` differ.
Two projects can therefore declare the same shared type, for example the same `commonTypes` record in a contracts library, as long as the definitions are identical. A conflicted item keeps its first definition for the reference check, so one conflict does not produce a flood of further errors.
## Merged output
Every object of the merged schema has its keys sorted ordinally at every depth. Arrays keep their source order. The schema is written with 2-space indentation.
## References
After combining, every reference in the schema must resolve over the combined schema:
- A name with `::` splits at the last `::` into the namespace and the local name. A name without `::` is local to the namespace that contains the reference. There is no fallback to the empty namespace.
- `memberOfTypes` entries, `principalTypes` and `resourceTypes` of an action, and `{"type": "Entity", "name": ...}` must resolve to an **entity type**.
- `{"type": "EntityOrCommon", "name": ...}` and a bare `{"type": "<name>"}` (any name that is not `String`, `Long`, `Boolean`, `Set`, `Record`, `Entity`, `Extension`, `EntityOrCommon`, `decimal`, `ipaddr`, `datetime` or `duration`) resolve to a common type or an entity type. The built-in names, with or without the `__cedar::` prefix, are not references and are not checked.
- The merge walks `shape` and `tags` of entity types, the common types, and the `context` of an action, through `Set` elements and `Record` attributes.
- `memberOf` of an action (action groups) is not checked.
An unresolved name is `CEDARM022`. It names every source that owns the containing item and gives the path of the reference, for example `/Billing/entityTypes/Invoice/memberOfTypes/0`.
## Stubs
Each entry of an externals file (a `[CedarExternal]` stub or a `MemberOf` string) must name an entity type that the combined schema defines. See [External References](../schema/external-references.md).
- The name must be qualified and the entity type must exist. Otherwise it is `CEDARM020`, with the stub's source and the path of the expected definition, for example `/Identity/entityTypes/Tenant`. A name without `::` is looked up in the empty namespace.
- A stub that declares attributes states the shape that its project relies on. Each declared attribute is checked against the inline `Record` shape of the owner's entity type. The attribute must exist, its type must be structurally equal (ignoring `required`), and its effective `required` must be equal. An absent `required` means `true`. Anything else is `CEDARM021`, and the message says whether the attribute is missing, the type differs or the `required` flag differs. An owner shape that is not an inline record counts as "attribute missing".
- A stub may declare fewer attributes than the owner defines. Only the declared ones are checked.
## Policies
Policies merge by name, compared ordinally, over all manifests.
- A policy whose `kind`, `statement` and `description` are identical in several sources becomes one entry with several sources. An absent `description` equals an absent one.
- A policy with the same name and different content is `CEDARM011`, with the path `/policies/<name>`.
- A `kind` other than `static` or `template` is `CEDARM005`.
## Merged policy manifest
The merged manifest has `formatVersion` and a `policies` array sorted by name. Each policy has the members `name`, `kind`, `description` (only when present), `statement` and `sources` (sorted). It has no `namespace` and no `assembly` member, because it covers several projects. See [Command-Line Reference](cli.md#the-merged-policy-manifest).
