---
title: "CI Recipe"
category: "merge"
order: 35
keywords: ["ci", "pipeline", "github actions", "put-schema", "aws verifiedpermissions", "artifacts", "cedar-merge", "recipe", "policy store"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > CI Recipe
# CI Recipe
The merge tool reads files from a folder. It does not fetch fragments from other repositories, from a package feed or from S3. Getting the files into one folder is the job of your pipeline. This page shows one way to do it. It is a sketch, not a tested pipeline: the file names and the AWS account settings are yours to fill in, and the pipeline itself was not run against Verified Permissions. The merged output of the example was accepted in one manual run, see [Verify with Verified Permissions](verify-with-verified-permissions.md).
## The flow
1. Each repository builds its project. The build task writes `bin/cedar/<AssemblyName>.cedar*.json`.
2. Each repository uploads those files as a build artifact, or to a bucket, under a name that identifies the project.
3. A central pipeline downloads the files of all projects into one folder, with one subfolder per project. The subfolder name becomes the source name, see [Inputs and Source Names](inputs.md#source-names).
4. The pipeline runs `cedar-merge merge`. A non-zero exit fails the pipeline, and the report says why.
5. The pipeline calls `aws verifiedpermissions put-schema` with the merged result.
## In each repository
```yaml
name: publish-cedar-fragments
on:
  push:
    branches: [main]
jobs:
  fragments:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.0.x
      - run: dotnet build -c Release
      - uses: actions/upload-artifact@v4
        with:
          name: cedar-billing
          path: src/Billing/bin/cedar/*.json
```
The build task writes the files to `bin/cedar` of each project that references `Oproto.Cedar` directly. With `TargetFrameworks`, each framework writes to a subfolder, so upload the folder of one framework. See [Cedar Schema](../schema/README.md#where-the-files-are-written).
## In the central pipeline
Collect the artifacts into one folder. The folder name of each project becomes its source name:
```bash
mkdir -p fragments
for project in billing identity orders; do
  mkdir -p "fragments/$project"
  # Replace this line with your download step: artifact download, aws s3 cp, a package feed.
  cp "downloads/cedar-$project/"*.json "fragments/$project/"
done
```
Merge them and fail on errors:
```bash
cedar-merge merge \
  --input fragments \
  --output-dir merged \
  --put-schema-out merged/put-schema.json \
  --cedar-validate
```
Exit code `1` means the merge found errors, for example an unresolved stub or a limit. `merged/merge-report.json` lists them. Exit code `2` means a usage or I/O error. Upload the report as an artifact of the run so that a developer can read the diagnostics without the logs.
A config file keeps the command short and puts the settings under version control:
```json
{
  "inputs": ["fragments"],
  "exclude": ["**/obj/**"],
  "output": {
    "directory": "merged",
    "putSchema": "merged/put-schema.json"
  },
  "cedar": { "validate": true }
}
```
```bash
cedar-merge merge --config merge.json
```
## Deploying
The merge tool writes files. It does not call AWS. The put-schema file is the input of the AWS CLI:
```bash
aws verifiedpermissions put-schema \
  --policy-store-id "$POLICY_STORE_ID" \
  --definition file://merged/put-schema.json
```
Creating or updating the policies in the store from `merged.cedarpolicies.json` is outside the tool. The manifest holds the statements, their kinds and their sources, so a script can read it, for example with `jq`:
```bash
jq -r '.policies[] | select(.kind == "static") | .name' merged/merged.cedarpolicies.json
```
## Notes
- Run the merge on every pull request of a repository that other repositories depend on, with the fragments of the other projects from their main branches. That finds a conflict before the merge.
- `--cedar-validate` needs the Cedar CLI on the runner: `cargo install cedar-policy-cli --locked`. Without it, the tool exits with 2. See [Command-Line Reference](cli.md#validating-with-the-cedar-cli).
- The template check for an unconstrained principal or resource is not part of the tool. Leave it to Verified Permissions and the Cedar CLI. This page does not claim when or how they report it. See [Profiles and Limits](profiles.md#what-is-not-checked).
- `tests/fixtures/cedar/validate.sh` is the in-repo example of this flow: it builds the example project, copies its fragments and a hand-written identity fragment into one folder, merges them and validates the result.
