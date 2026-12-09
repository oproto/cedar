# Cedar validation fixture

This directory holds the hand-written parts of the `cedar-validation` CI job. Nothing of `Billing` is written by hand: the source generator emits the schema (entities, records and actions), the external references and the policies from `examples/Oproto.Cedar.Examples`, and the `Oproto.Cedar` build task writes them to files.

`validate.sh` does this:

1. Deletes `examples/Oproto.Cedar.Examples/bin/cedar` and builds the example in Release. The build task writes `Oproto.Cedar.Examples.cedarschema.json`, `Oproto.Cedar.Examples.cedarexternals.json` and `Oproto.Cedar.Examples.cedarpolicies.json` to that folder. The script fails when one of them is missing.
2. Checks the generated schema with `jq`: `Billing::Invoice` is a member of `Identity::Tenant`, the schema has no `Identity::Tenant` entry, the three actions (`Void`, `approveInvoice`, `readInvoice`) exist, `approveInvoice` has the context `Billing::RequestContext` and `readInvoice` has `Billing::ReadContext`. Both contexts derive from the base class `CallerContext`, so each one has the flattened attributes `MfaPresent` and `RequestId`, and the schema has no `CallerContext` type. It also checks that the externals file lists `Identity::Tenant` with the attribute `Plan`.
3. Checks the policy manifest with `jq`: the five policy names, exactly one `template` (`DelegatedRead`), no `@` annotation in any statement and `Billing::Action` in every statement.
4. Builds `Oproto.Cedar.Merge.Tool` in Release and copies the three generated files to `artifacts/cedar/fragments/billing/` and the files of `identity/` to `artifacts/cedar/fragments/identity/`. These two folders are the two sources of the merge.
5. Runs `cedar-merge merge --input artifacts/cedar/fragments --output-dir artifacts/cedar --cedar-validate`. The tool merges both sources into `merged.cedarschema.json` and `merged.cedarpolicies.json`, and runs `cedar validate` on the merged schema and the merged policies. It must exit 0.
6. Writes the statements of the merged manifest, static policies and the template, to `artifacts/cedar/policies.cedar` (`jq -r '[.policies[].statement] | join("\n\n")'`).
7. Negative check 1: the merge tool on a folder with only the billing source must exit 1, name `Identity::Tenant` and write no merged schema. This shows that a stub is a reference and not a definition.
8. Negative check 2: `policies-invalid.cedar` with the merged schema must fail with exit code 3 and name `Nope`.
9. Negative check 3: the merged schema with `Billing.actions` emptied must fail the generated policies with exit code 3 and name `readInvoice`. This shows that the policies are checked against the generated actions.

10. Probe check: copies the example fragments, the identity fixture and `probe-empty-applies-to/` to `artifacts/cedar/fragments-with-probe/` and runs `cedar-merge merge --cedar-validate --put-schema-out` on them into `artifacts/cedar/with-probe`. It must exit 0, the merged schema must keep the empty `principalTypes` and `resourceTypes` arrays of the probe, and the put-schema file must hold the two probe actions.
11. Multi-type actions: builds `multi-actions` in Release (its output is separate from the example, so the checks above do not change), checks with `jq` that `view` lists `["Identity::Group", "Identity::User"]` as `principalTypes` and `["Shipping::Parcel", "Shipping::Shipment"]` as `resourceTypes` that the manifest has the four policies, that `CancelOrReroute` and `CancelOrHold` hold `action in [Shipping::Action::"cancel", ...]` in the order written (action sets, `a.In(...)`) and that `CancelOrReroute` reads `context.MfaPresent`, copies the three files and `identity/` to `artifacts/cedar/fragments-multi/`, and runs `cedar-merge merge --cedar-validate` on them into `artifacts/cedar/multi`. It must exit 0. It then validates `policies-multi-valid.cedar` against the merged schema (exit 0) and runs negative check 4: `policies-multi-invalid.cedar` must fail with exit code 3 and name `Label`. The Cedar CLI 4.15.0 checks an attribute against every resource type of the action.
| File | Role |
|------|------|
| `identity/Identity.cedarschema.json` | Hand-written schema of the owner of `Identity::User`, `Identity::Group` and `Identity::Tenant` |
| `identity/Identity.cedarexternals.json` | Its externals file (no external types), so the folder is a complete merge source |
| `probe-empty-applies-to/Probe.cedarschema.json`, `Probe.cedarexternals.json` | A probe for Verified Permissions: a project `Probe` with an action whose `principalTypes` and `resourceTypes` are both empty, and one whose `resourceTypes` is empty. The files are the generator output for the source in `ProbeFixtureTests`, which fails when they differ. The Cedar CLI accepts them. Whether the service does is not known: see [Verify with Verified Permissions](../../../docs/merge/verify-with-verified-permissions.md#probe-empty-appliesto-arrays) |
| `multi-actions/MultiActions.csproj`, `Shipping.cs` | A separate project (not in the solution, `AssemblyName` `Oproto.Cedar.Fixtures.MultiActions`) with one action `view` for two principal types and two resource types, two typed policies that each name one resource type, and two action-set policies (`a.In(...)`: two constants that share the context `RequestContext`, and a constant with an enum member). The generator writes its fragment to `multi-actions/bin/cedar` |
| `policies-multi-valid.cedar` | Raw policies that must validate against the merged multi-type schema: one reads `Status`, which both resource types have, and one narrows to `Shipping::Parcel` before it reads `Label` |
| `policies-multi-invalid.cedar` | A raw policy that reads `resource.Label` on an unconstrained resource, where only `Parcel` has `Label`. It must fail with exit code 3 (negative check 4) |
| `policies-invalid.cedar` | A policy that uses `resource.Nope` and must not validate (negative check) |
| `validate.sh` | The script that CI runs. It builds and runs the merge tool from the repository |

Two files that earlier versions of this directory held are removed. `policies.cedar` was a hand-written policy and `billing-actions.cedarschema.json` a hand-written `Billing` action, because the generator did not emit policies or actions. Both are generated now, so the check validates what the generator writes. The owner fixture and the negative policy stay hand-written because they stand for things that another project owns or that must be wrong on purpose.

Run it from the repository root. The script needs `cedar` (the CLI version is pinned by `CEDAR_CLI_VERSION` in `.github/workflows/test.yml`), `jq` and the .NET SDK:

```bash
bash tests/fixtures/cedar/validate.sh
```
