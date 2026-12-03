# Cedar validation fixture

This directory holds the hand-written parts of the `cedar-validation` CI job. The schema of `Billing` is not written by hand: the source generator emits it from `examples/Oproto.Cedar.Examples` and the `Oproto.Cedar` build task writes it to a file.

`validate.sh` does this:

1. Deletes `examples/Oproto.Cedar.Examples/bin/cedar` and builds the example in Release. The build task writes `Oproto.Cedar.Examples.cedarschema.json` and `Oproto.Cedar.Examples.cedarexternals.json` to that folder. The script fails when either file is missing.
2. Checks with `jq` that `Billing::Invoice` is a member of `Identity::Tenant`, that the schema has no `Identity::Tenant` entry and that the externals file lists `Identity::Tenant` with the attribute `Plan`.
3. Deep-merges the generated schema with the two schemas below (`jq -s '.[0] * .[1] * .[2]'`) into `artifacts/cedar/merged.cedarschema.json`. The merge tool does not exist yet, so this stands in for it.
4. Runs `cedar validate` on the merged schema and `policies.cedar`. It must exit 0.
5. Negative check 1: the generated schema alone must fail with exit code 1 and name `Identity::Tenant`. This shows that a stub is a reference and not a definition.
6. Negative check 2: `policies-invalid.cedar` must fail with exit code 3 and name `Nope`.

| File | Role |
|------|------|
| `identity.cedarschema.json` | Hand-written schema of the owner of `Identity::User` and `Identity::Tenant` |
| `billing-actions.cedarschema.json` | Hand-written `Billing` action, because the generator does not emit actions |
| `policies.cedar` | A policy that must validate |
| `policies-invalid.cedar` | A policy that uses `resource.Nope` and must not validate |
| `validate.sh` | The script that CI runs |

Run it from the repository root. The script needs `cedar` (the CLI version is pinned by `CEDAR_CLI_VERSION` in `.github/workflows/test.yml`), `jq` and the .NET SDK:

```bash
bash tests/fixtures/cedar/validate.sh
```
