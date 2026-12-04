---
title: "Verify with Verified Permissions"
category: "merge"
order: 38
keywords: ["verified permissions", "verify", "manual", "put-schema", "create-policy", "create-policy-template", "policy store", "STRICT", "dry run", "verify.sh"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Verify with Verified Permissions
# Verify with Verified Permissions
The Cedar CLI validates the output of the generator and the merge tool in CI. `tests/verified-permissions/verify.sh` is a script that the maintainer runs by hand to check the output against the Amazon Verified Permissions service itself. One run has been done, see [Result of the first run](#result-of-the-first-run). The script is never part of CI and nothing runs it automatically, because it creates resources in an AWS account.
## What the script does
1. Reads the merged output folder of `cedar-merge`.
2. Prints the AWS account id and the region, and asks for confirmation. Without the confirmation it does nothing.
3. Creates a temporary policy store with validation mode `STRICT` and deletion protection disabled.
4. Calls `aws verifiedpermissions put-schema` with the put-schema file.
5. Creates every static policy of the merged policy manifest with `create-policy`, and every template with `create-policy-template`, passing `name/<policy name from the manifest>` as `--name`. It then looks each one up by that name and checks once that a second policy with the same name is rejected.
6. Prints `ok <name>` for each success and `FAIL <name>: <service error>` with the exact error text of the service for each failure.
7. Deletes the policy store when the script ends, from a trap, so also after a failed call, a failed policy or Ctrl-C. If the delete fails, the script says so, prints the policy store id and the command to delete it by hand, and exits with 1.
The exit code is 0 when every call succeeded, 1 when a call failed and 2 for a usage error.
## Prepare the input
The input is the output folder of the merge, built from the generated fragments of the example project and the identity fixture, as `tests/fixtures/cedar/validate.sh` does. After `validate.sh` has run, `artifacts/cedar/fragments` holds both sources:
```bash
dotnet run --project Oproto.Cedar.Merge.Tool -c Release -- merge \
  --input artifacts/cedar/fragments \
  --output-dir artifacts/cedar/verify \
  --put-schema-out artifacts/cedar/verify/put-schema.json
```
The folder must hold `put-schema.json` and `merged.cedarpolicies.json`. Use `--schema` and `--policies` to name other files.
## Run it
Start with a dry run. It needs no AWS credentials, calls nothing and prints every command, with the statement of each policy:
```bash
bash tests/verified-permissions/verify.sh --dry-run --profile verify --region us-east-1 artifacts/cedar/verify
```
Then run it against an account that is safe to use for a test:
```bash
bash tests/verified-permissions/verify.sh --profile verify --region us-east-1 artifacts/cedar/verify
```
| Option | Meaning |
|--------|---------|
| `--profile <name>` | The AWS CLI profile. Without it, `AWS_PROFILE` must be set, or `AWS_ACCESS_KEY_ID` for credentials from the environment. |
| `--region <name>` | The region. Without it, `AWS_REGION` or `AWS_DEFAULT_REGION` must be set. |
| `--yes` | Skips the question. Without `--yes` the script asks you to type `yes` and refuses to run when there is no terminal. |
| `--dry-run` | Prints the commands and calls nothing. No confirmation is needed, because nothing happens. |
| `--schema <file>`, `--policies <file>` | The put-schema file and the merged policy manifest, when they are not in the folder under their default names. |
The script needs `bash`, `jq` and the AWS CLI. It does not read or print credentials. The AWS CLI resolves them, and the script only looks up the account id with `aws sts get-caller-identity`. The IAM identity needs `verifiedpermissions:CreatePolicyStore`, `PutSchema`, `CreatePolicy`, `CreatePolicyTemplate` and `DeletePolicyStore`, and `sts:GetCallerIdentity`.
A policy store that the script created has the description `oproto-cedar-verify-<UTC time>`. If the script is killed before it can delete the store, or while `create-policy-store` is in flight, look for that description in the console and delete the store.
## What the run is meant to check
Each assumption is a place where the real service may disagree with the Cedar CLI or with our reading of the documentation. The column on the right says what the first run established.
| Assumption | How the run shows it | First run |
|------------|----------------------|-----------|
| **Empty `appliesTo` arrays.** An action without a principal or a resource gets `"principalTypes": []` or `"resourceTypes": []`, because the Cedar CLI rejects an `appliesTo` without them. The service may reject empty arrays. | `put-schema` fails. The example project has no such action. A separate probe has two: see [Probe: empty `appliesTo` arrays](#probe-empty-appliesto-arrays). | Confirmed by the probe: `put-schema` accepted an action with both arrays empty and an action with an empty `resourceTypes`. |
| **The put-schema wrapper.** The file is `{"cedarJson": "<compact schema as a string>"}`, passed as `--definition file://...`. | `put-schema` accepts the file, and the printed namespaces match the merged schema. | Confirmed: `put-schema` accepted the file. |
| **How the 100000-byte limit is counted.** `CEDARM031` measures the compact UTF-8 schema. The service may count another form, for example the escaped string in the wrapper. | The script prints the size of the `cedarJson` string. To find the boundary, merge with `--max-schema-bytes` raised, and put schemas of growing size. Record the size at which `put-schema` fails. | Not exercised: the schema was 1536 bytes. |
| **Templates.** Templates are created with `create-policy-template` from the generated statement. The service has a check for an unconstrained template that the merge tool does not have. | Every template in the manifest is created, or the service error is printed. | Confirmed: the template of the example was created. |
| **Policy names.** The `name` field of `create-policy` and `create-policy-template` is unique in the store, is at most 150 characters, matches `[a-zA-Z0-9-/_]*`, and can stand in for the policy ID as `name/<name>` according to the API reference. The script sends `name/<manifest name>` as `--name`. The merge tool checks the pattern and a length of 145 characters before the service does (`CEDARM035`, see [Profiles and Limits](profiles.md#policy-names)). | Each policy is created, `get-policy` finds it by that name, and a second policy with the same name is rejected with a `ConflictException`. | Confirmed, with the `name/` prefix required on create: see the second run. The pattern, the length limit and the rules for template names are from the API reference and have not been tried against the service. |
| **Cedar 4 acceptance of the generated text.** The Cedar CLI is pinned to one version (`CEDAR_CLI_VERSION` in `test.yml`). The service runs its own Cedar version. | Every static policy is created under `STRICT` validation, or the service error is printed. | Confirmed for the four static policies of the example. |
Under `STRICT` mode the service validates each policy against the schema, so a failing policy that the Cedar CLI accepted is a finding too.
## Result of the first run
2026-12-03, run by the maintainer on the merged output of the example project and the identity fixture (`policies created: 5 of 5, failed: 0`):
- The service accepted the put-schema file, so the `{"cedarJson": ...}` wrapper works.
- The four static policies and the one template of the example were created under `STRICT` validation. The generated Cedar text, including the typed policies, was accepted.
- Not exercised by this input: a schema near the 100000-byte limit, and annotations in policy text (the generator writes none). Empty `appliesTo` arrays were exercised by the probe run below.
- The first attempt failed before anything was created because the script passed `--deletion-protection mode=DISABLED`. The AWS CLI takes the plain value `DISABLED`. The script was fixed.
- The `create-policy` and `create-policy-template` calls of the AWS CLI have a `name` field. The first run did not set it.

The second run, the same day, passed the manifest name as `--name`:
- The service rejected the plain name with `Name must start with 'name/' prefix`. With the prefix (`name/ApproversNeedMfa`), the four static policies and the template were created, `get-policy` and `get-policy-template` found each one by that name, and a second policy with the same name was rejected with a `ConflictException`. Policy names are therefore usable as stable identities. The script now always sends the prefixed name. A third run with that final script passed in the same way: `policies created: 5 of 5, failed: 0`, every lookup by name worked, the duplicate name was rejected, and the policy store was deleted.
- Not exercised: names with characters outside `[a-zA-Z0-9-/_]`, names at the length limit, and whether `update-policy` or a policy store alias interacts with names.
## Probe: empty `appliesTo` arrays
The generator writes `"principalTypes": []` or `"resourceTypes": []` for an action that declares no `Principal` or `Resource`, and the Cedar CLI accepts it. Whether Verified Permissions accepts it in `put-schema` is not known. The folder `tests/fixtures/cedar/probe-empty-applies-to` is a fragment of a project `Probe` with the namespace `Probe`, one entity type `Subject` and two actions:
| Action | `principalTypes` | `resourceTypes` |
|--------|------------------|-----------------|
| `probeNoPrincipalNoResource` | `[]` | `[]` |
| `probeNoResource` | `["Probe::Subject"]` | `[]` |
The files are the output of the generator for a small C# source, and `ProbeFixtureTests` in the generator tests fails when they differ from it. `validate.sh` merges the probe with the example and the identity fixture and runs `cedar validate` on the result. Nothing has been run against the service.
To run the probe, add its folder as one more source before the merge. After `validate.sh` has built `artifacts/cedar/fragments`:
```bash
cp -R tests/fixtures/cedar/probe-empty-applies-to artifacts/cedar/fragments/probe
dotnet run --project Oproto.Cedar.Merge.Tool -c Release -- merge \
  --input artifacts/cedar/fragments \
  --output-dir artifacts/cedar/verify-probe \
  --put-schema-out artifacts/cedar/verify-probe/put-schema.json
bash tests/verified-permissions/verify.sh --dry-run --profile verify --region us-east-1 artifacts/cedar/verify-probe
bash tests/verified-permissions/verify.sh --profile verify --region us-east-1 artifacts/cedar/verify-probe
```
The merge must print `sources 3, namespaces 3, ... actions 5`. Remove `artifacts/cedar/fragments/probe` afterwards, so that a later [normal run](#prepare-the-input) does not include it.
What to look at in the output of the real run:
- The `== Put the schema` step. `ok put-schema` followed by `{"namespaces":["Billing","Identity","Probe"],...}` means the service accepts empty arrays on one or both sides.
- `FAIL put-schema: <error>` is the finding. The script then does not create the policies and deletes the policy store. Nothing else is needed from that run.
- If `put-schema` is accepted, the policies are created as in a normal run. Their result is not part of the probe.
What to record, in the pull request or in an issue, and to add to the results above: the date and region, `ok put-schema` or the exact error text of the service, and which of the two actions the error names, if it names one. To tell the two apart when the first run fails, make a second merge with only the `probeNoResource` action: edit a scratch copy of the probe's schema file and remove the other action.
If the service rejects an empty array, the generator output for an action without a principal or resource has to change. That is a change to the generated schema and a decision for the maintainer.
## Result of the probe run
2026-12-04 (UTC time of the service), run by the maintainer on the merged output of the example project, the identity fixture and the probe folder (`policies created: 5 of 5, failed: 0`):
- `put-schema` accepted the schema and printed `"namespaces":["Billing","Identity","Probe"]`. The schema therefore contained `probeNoPrincipalNoResource` (both `principalTypes` and `resourceTypes` empty) and `probeNoResource` (an empty `resourceTypes`), and the service accepted both under `STRICT` validation.
- The policies were created as in a normal run.
- Still not exercised: a schema near the 100000-byte limit, and annotations in policy text (the generator writes none).
## What to record afterwards
Write the result in the pull request or in an issue, and add to the result above:
- The date, the region, the AWS CLI version (the script prints it), and the version of `cedar-merge` and of the Cedar CLI that built and validated the input.
- For each assumption above: confirmed, or the exact error text of the service.
- The schema size that the script printed, and the largest size that `put-schema` accepted, if you probed the limit.
- Every policy and template that failed, with its error text.
- Whether the policy store was deleted. If a delete failed, the id of the store that was left.
## See also
- [CI Recipe](ci-recipe.md): the pipeline that calls `put-schema` for real
- [Profiles and Limits](profiles.md): the limits that the merge tool checks
- [Command-Line Reference](cli.md#the-put-schema-file): the put-schema file
