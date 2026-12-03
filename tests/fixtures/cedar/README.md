# Cedar validation fixture

This directory holds the hand-written parts of the `cedar-validation` CI job. Nothing of `Billing` is written by hand: the source generator emits the schema (entities, records and actions), the external references and the policies from `examples/Oproto.Cedar.Examples`, and the `Oproto.Cedar` build task writes them to files.

`validate.sh` does this:

1. Deletes `examples/Oproto.Cedar.Examples/bin/cedar` and builds the example in Release. The build task writes `Oproto.Cedar.Examples.cedarschema.json`, `Oproto.Cedar.Examples.cedarexternals.json` and `Oproto.Cedar.Examples.cedarpolicies.json` to that folder. The script fails when one of them is missing.
2. Checks the generated schema with `jq`: `Billing::Invoice` is a member of `Identity::Tenant`, the schema has no `Identity::Tenant` entry, the three actions (`Void`, `approveInvoice`, `readInvoice`) exist, `approveInvoice` has the context `Billing::RequestContext` and `readInvoice` has `Billing::ReadContext`. Both contexts derive from the base class `CallerContext`, so each one has the flattened attributes `MfaPresent` and `RequestId`, and the schema has no `CallerContext` type. It also checks that the externals file lists `Identity::Tenant` with the attribute `Plan`.
3. Checks the policy manifest with `jq`: the five policy names, exactly one `template` (`DelegatedRead`), no `@` annotation in any statement and `Billing::Action` in every statement.
4. Writes the statements of the manifest, static policies and the template, to `artifacts/cedar/policies.cedar` (`jq -r '[.policies[].statement] | join("\n\n")'`).
5. Deep-merges the generated schema with `identity.cedarschema.json` (`jq -s '.[0] * .[1]'`) into `artifacts/cedar/merged.cedarschema.json`. The merge tool does not exist yet, so this stands in for it.
6. Runs `cedar validate` on the merged schema and the generated policies. It must exit 0.
7. Negative check 1: the generated schema alone must fail with exit code 1 and name `Identity::Tenant`. This shows that a stub is a reference and not a definition.
8. Negative check 2: `policies-invalid.cedar` must fail with exit code 3 and name `Nope`.
9. Negative check 3: the merged schema with `Billing.actions` emptied must fail the generated policies with exit code 3 and name `readInvoice`. This shows that the policies are checked against the generated actions.

| File | Role |
|------|------|
| `identity.cedarschema.json` | Hand-written schema of the owner of `Identity::User`, `Identity::Group` and `Identity::Tenant` |
| `policies-invalid.cedar` | A policy that uses `resource.Nope` and must not validate (negative check) |
| `validate.sh` | The script that CI runs |

Two files that earlier versions of this directory held are removed. `policies.cedar` was a hand-written policy and `billing-actions.cedarschema.json` a hand-written `Billing` action, because the generator did not emit policies or actions. Both are generated now, so the check validates what the generator writes. The owner fixture and the negative policy stay hand-written because they stand for things that another project owns or that must be wrong on purpose.

Run it from the repository root. The script needs `cedar` (the CLI version is pinned by `CEDAR_CLI_VERSION` in `.github/workflows/test.yml`), `jq` and the .NET SDK:

```bash
bash tests/fixtures/cedar/validate.sh
```
