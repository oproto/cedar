---
title: "Actions and Policies"
category: "policies"
order: 20
keywords: ["actions", "policies", "policy manifest", "cedarpolicies.json", "PoliciesJson", "CedarActionNames", "CedarPolicy", "CedarActions", "template"]
---
[Documentation](../README.md) > Actions and Policies

# Actions and Policies

Oproto.Cedar declares the actions of a project and its policies in code, next to the entities. The same source generator and build task as for the [Cedar schema](../schema/README.md) turn them into files. This page is the overview. The other pages cover the details:

- [Actions](actions.md): the two declaration styles, defaults, several principal and resource types, context, and the generated constants
- [Policies](policies.md): raw Cedar text, templates, the typed form and the expressions it accepts

## What the build produces

| Output | Content |
|--------|---------|
| `"actions"` in `<AssemblyName>.cedarschema.json` | One entry per declared action, with its `appliesTo` principal, resource and context types |
| `CedarActionNames` in `<AssemblyName>.Cedar.Generated` | One `const string` per action, so code can name an action without a string literal. Only when the project declares actions. |
| `CedarTypeNames.ActionType` in `<AssemblyName>.Cedar.Generated` | The qualified action type, for example `Billing::Action`. It is one of the constants of the generated type names, see [Generated type names](../schema/declaring-entities.md#generated-type-names). |
| `CedarFragment.PoliciesJson` | The policy manifest as a `const string`. Only when the project declares policies. |
| `<AssemblyName>.cedarpolicies.json` | The policy manifest, written by the build task to `bin/cedar/` |

A project without actions and without policies produces the same files as before. `CedarFragment` and the schema files do not change for it.

## The policy manifest

The manifest is one JSON file per project. Each policy has a name, a kind, an optional description and the Cedar text of the policy. The policies are sorted by name (ordinal), and the layout uses 2-space indentation like the other files.

```json
{
  "formatVersion": 1,
  "assembly": "Billing",
  "namespace": "Billing",
  "policies": [
    {
      "name": "DelegatedRead",
      "kind": "template",
      "statement": "permit (\n    principal == ?principal,\n    action == Billing::Action::\"readInvoice\",\n    resource == ?resource\n);"
    },
    {
      "name": "finance-can-read-invoices",
      "kind": "static",
      "description": "Finance reads open invoices.",
      "statement": "permit (\n    principal is Identity::User in Identity::Group::\"finance\",\n    action == Billing::Action::\"readInvoice\",\n    resource is Billing::Invoice\n)\nwhen { resource.Status != \"Paid\" };"
    }
  ]
}
```

- `kind` is `template` when the text contains a `?principal` or `?resource` slot, and `static` otherwise. The typed form never produces a template.
- `description` is present only when the policy declares one.
- The statements carry no `@id` annotation or any other annotation. Whether Amazon Verified Permissions accepts annotations in static policies has not been verified. The policy name does not need one: `create-policy` takes a `name` parameter, and a manual run confirmed that the manifest name works there when it is sent as `name/<name>`. See [Verify with Verified Permissions](../merge/verify-with-verified-permissions.md).
- Verified Permissions limits a policy name to the characters `a-z A-Z 0-9 - / _` and 150 characters, according to its API reference. The generator does not check the name, because it is not tied to one target. The merge tool does, in the `verified-permissions` profile: a merged policy, static or template, whose name has another character or is longer than 145 characters (150 minus the 5 characters of `name/`, because it is not known whether the service counts the prefix) is `CEDARM035`. See [Profiles and Limits](../merge/profiles.md#policy-names). Whether the same pattern applies to the names of policy templates is not verified.
- A manifest is deterministic: the same code gives the same bytes, whatever the order of the files in the project.

`formatVersion` is the number `1` and `assembly` is the name of the compilation that wrote the file. `cedar validate --policies` reads Cedar text, not this manifest. The [merge tool](../merge/README.md) merges the manifests of several projects and runs `cedar validate` on the result (`--cedar-validate`). To validate the policies of one project alone with the Cedar CLI, join the statements:

```bash
jq -r '[.policies[].statement] | join("\n\n")' bin/cedar/MyProject.cedarpolicies.json > policies.cedar
```

`tests/fixtures/cedar/validate.sh` merges the example with the owner fragment of the identity types using `cedar-merge` and validates the merged policies against the merged schema.

## Where the policy file is written

The build task writes `<AssemblyName>.cedarpolicies.json` next to the two schema files, with the same rules:

- It is written only when the project has at least one policy. A project without policies leaves no policies file.
- `GenerateCedarFragment`, `CedarFragmentOutputDirectory`, the `$(TargetFramework)` subfolder with `TargetFrameworks` and the one trailing `\n` work as described in [Cedar Schema](../schema/README.md#where-the-files-are-written).
- The build deletes the policies file before the compile and when the task starts, so a failed build leaves no stale file. With `GenerateCedarFragment` set to `false` the task does not run and a file of an earlier build stays as it is.
- The file is part of the item `@(CedarFragmentFile)`.
- A project that declares `[CedarActions]` or `[CedarPolicy]` and gets no `CedarFragment` fails the build with an `Oproto.Cedar:` error, like a project with entities.

## Errors suppress the output

Any `CEDAR` error of the project, from the schema side or from actions and policies, stops the generator from emitting `CedarFragment`, `CedarActionNames` and `CedarTypeNames`. A policy that cannot be translated therefore never leaves a partly valid set of files. The messages and fixes are on the [Diagnostics](../schema/diagnostics.md) page: `CEDAR008` to `CEDAR012` are the new ones, and `CEDAR006` also covers duplicate action names, action containers and policy names.

A project that declares only actions or only policies still needs `[assembly: CedarNamespace(...)]` (`CEDAR001`). Its schema has an empty `entityTypes`.

## Limits

- The typed form is translated from the syntax at build time. In an IDE, the text of a typed policy can stay stale when only another file changes (for example the namespace or the representation of an enum) until the next full build. Command-line builds are always fresh.
- An action without a principal type or without a resource type is written with an empty array on that side. The Cedar CLI accepts it, and a manual run confirmed that Amazon Verified Permissions accepts it too: `put-schema` took an action with both arrays empty and an action with an empty `resourceTypes`. See [Verify with Verified Permissions](../merge/verify-with-verified-permissions.md).
- Policy names are unique within a project. The merge tool merges policies by name across projects: identical declarations collapse into one, and the same name with different content is `CEDARM011`. See [Merge Rules](../merge/merge-rules.md#policies).
- Deploying policies to Verified Permissions, action groups, policies linked to a template and a runtime `IsAuthorized` call are out of scope. See the [roadmap](../ROADMAP.md).
