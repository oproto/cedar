---
title: "Merge Tool"
category: "merge"
order: 30
keywords: ["merge", "cedar-merge", "Oproto.Cedar.Merge", "fragments", "CedarMerger", "target profile", "verified permissions", "put-schema", "merged schema"]
---
[Documentation](../README.md) > Merge Tool
# Merge Tool
Each project that references `Oproto.Cedar` writes a schema fragment, a file of external references and, when it has policies, a policy manifest to `bin/cedar`. The merge tool reads the fragments of all projects, combines them into one Cedar schema and one policy manifest, resolves the references between projects and checks the result against a target profile. Today the only profile is Amazon Verified Permissions (`verified-permissions`).
The merge is two pieces:
- `Oproto.Cedar.Merge` is a library. `CedarMerger.Merge` works in memory on `FragmentSource` objects and has no file access. `FragmentFolder.Discover` reads a folder. See [Library](library.md).
- `Oproto.Cedar.Merge.Tool` is the .NET tool `cedar-merge`, a command-line wrapper around the library. See [Command-Line Reference](cli.md).
Nothing is published to NuGet yet, so build the tool from source (see [Getting Started](../getting-started/README.md#build-from-source)) and run it with `dotnet Oproto.Cedar.Merge.Tool.dll merge ...`.
## What it does
1. **Discovers** the fragments in one or more folders. See [Inputs and Source Names](inputs.md).
2. **Loads** each file and checks `formatVersion`, the layout and the `assembly` member.
3. **Combines** the schemas by namespace, section and item name. Identical definitions of the same item collapse into one, different ones are an error. See [Merge Rules](merge-rules.md).
4. **Resolves** every type reference over the combined schema, and checks that each stub (`[CedarExternal]`) has a definition and that the attributes it declares match it.
5. **Merges the policies** by name.
6. **Checks the target profile**, for example the size limits of Verified Permissions. See [Profiles and Limits](profiles.md).
7. **Writes** the merged schema, the merged policy manifest and a report. With `--cedar-validate` it first runs `cedar validate` on the result.
A stage that finds errors stops the later stages, and all errors of that stage are reported together. Warnings never stop anything.
## A first run
Collect the files of two projects in one folder, one subfolder per project:
```bash
mkdir -p fragments/billing fragments/identity
cp Billing/bin/cedar/Billing.cedar*.json fragments/billing/
cp Identity/bin/cedar/Identity.cedar*.json fragments/identity/
dotnet Oproto.Cedar.Merge.Tool.dll merge --input fragments --output-dir merged
```
The tool writes `merged/merged.cedarschema.json`, `merged/merged.cedarpolicies.json` and `merged/merge-report.json`, and prints one line to stdout:
```text
Merge succeeded: sources 2, namespaces 2, entity types 4, common types 3, actions 3, policies 5, warnings 0.
```
Exit code `0` means success, `1` means the merge found errors (only the report is written), and `2` means a usage or I/O error (nothing is written).
## A single project
A project does not need a second project to be merged. The merge also runs on one source, and it then does the same work as for several: it writes the schema in a stable form, writes the put-schema wrapper file (`--put-schema-out`) and checks the profile limits, including the policy names.
```bash
dotnet Oproto.Cedar.Merge.Tool.dll merge --input Identity/bin/cedar --output-dir merged --put-schema-out merged/put-schema.json
```
```text
Merge succeeded: sources 1, namespaces 1, entity types 3, common types 0, actions 0, policies 0, warnings 0.
```
- A self-contained project, one without stubs (`[CedarExternal]`) and without a `MemberOf` that names another project, merges alone. `merged.cedarschema.json` and `put-schema.json` are then the input of `aws verifiedpermissions put-schema`.
- A project that has stubs fails with `CEDARM022` until the projects that define the referenced types are merged with it. The report names each reference that does not resolve. The example project of this repository, merged without the `Identity` fixture, fails this way for `Identity::User` and `Identity::Tenant`.
- The merged policy manifest is not directly deployable. No deploy tool exists. Each policy is created with `aws verifiedpermissions create-policy` (a static policy) or `create-policy-template` (a template), with the name `name/<policy name>` and the statement from the manifest. [Verify with Verified Permissions](verify-with-verified-permissions.md) has a script that does this in a temporary policy store.
## Output
| File | Content |
|------|---------|
| `merged.cedarschema.json` | The merged Cedar JSON schema. Keys are sorted at every depth, so the same input always gives the same bytes. `cedar validate --schema-format json` reads it. |
| `merged.cedarpolicies.json` | The merged policy manifest, with the sources of each policy. See [Command-Line Reference](cli.md#the-merged-policy-manifest). |
| `merge-report.json` | Sources, counts and every diagnostic. See [Command-Line Reference](cli.md#the-report). |
| put-schema file | The input of `aws verifiedpermissions put-schema`. Written only when requested. |
Every output file is UTF-8 without a byte order mark, with LF line breaks and one trailing newline. Output contains no timestamp, no version and no absolute path.
## What it does not do
- It does not fetch fragments. Getting the files of every repository into one folder is the job of the pipeline, see [CI Recipe](ci-recipe.md).
- It does not deploy anything. It writes a file that `aws verifiedpermissions put-schema` can read. One manual run of the example output against Verified Permissions was accepted, see [Verify with Verified Permissions](verify-with-verified-permissions.md).
- It does not parse Cedar policy text. The check for a policy template whose principal or resource is unconstrained is not implemented, because it needs a Cedar parser. Run `cedar validate` (`--cedar-validate`) and Verified Permissions for that. See [Profiles and Limits](profiles.md#what-is-not-checked).
- It does not compare schemas between runs, and it has no action hierarchies or stock types.
## Pages
- [Inputs and Source Names](inputs.md): folders, config sources, naming, exclude, and the `formatVersion` and `assembly` members
- [Merge Rules](merge-rules.md): combining, conflicts, references, stubs and policies
- [Profiles and Limits](profiles.md): the Verified Permissions limits and how to change them
- [Command-Line Reference](cli.md): every option, the config file, outputs and exit codes
- [CI Recipe](ci-recipe.md): a pipeline that merges the fragments and calls `put-schema`
- [Verify with Verified Permissions](verify-with-verified-permissions.md): a manual script that checks the merged output against the real service, and a probe for empty `appliesTo` arrays
- [Library](library.md): `CedarMerger`, `FragmentFolder`, `MergeResult` and a custom `ITargetProfile`
- [Diagnostics](diagnostics.md): `CEDARM001` to `CEDARM102`
