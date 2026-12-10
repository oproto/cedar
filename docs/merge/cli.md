---
title: "Command-Line Reference"
category: "merge"
order: 34
keywords: ["cedar-merge", "cli", "options", "--input", "--config", "--exclude", "--output-dir", "--put-schema-out", "--cedar-validate", "--cedar-path", "exit codes", "config file", "report", "put-schema"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Command-Line Reference
# Command-Line Reference
```text
cedar-merge merge [options]
cedar-merge --help | -h
cedar-merge --version
```
`cedar-merge` is the tool command of the `Oproto.Cedar.Merge.Tool` package. Until a package is published, run the built tool with `dotnet Oproto.Cedar.Merge.Tool.dll merge ...`. Without arguments, the tool prints the help and exits with 0. `merge --help` prints it too. The parser is hand written, so an invalid command line exits with 2. Every option that takes a value also accepts `--name=value`. A value that starts with `-` must use that form.
## Options of `merge`
| Option | Value | Meaning |
|--------|-------|---------|
| `-i`, `--input` | folder | Folder to search recursively for fragment files. Repeatable. |
| `-c`, `--config` | file | JSON config file. See [The config file](#the-config-file). |
| `--exclude` | glob | Skip files whose path relative to the input folder matches. Repeatable. See [Inputs and Source Names](inputs.md#excluding-files). |
| `--profile` | name | Target profile. Default and only value: `verified-permissions`. |
| `--output-dir` | folder | Write `merged.cedarschema.json`, `merged.cedarpolicies.json` and `merge-report.json` to this folder. |
| `--schema-out` | file | The merged schema file. |
| `--policies-out` | file | The merged policy manifest file. |
| `--report-out` | file | The report file. |
| `--put-schema-out` | file | The input file for `aws verifiedpermissions put-schema`. Written only when given. |
| `--max-schema-bytes` | n | Profile limit, default 100000. |
| `--max-namespaces` | n | Profile limit, default 100. |
| `--max-policy-bytes` | n | Profile limit, default 10000. |
| `--max-templates` | n | Profile limit, default 40. |
| `--max-policy-name-length` | n | Profile limit, default 145. |
| `--schema-size-warning-percent` | n | Warn (`CEDARM102`) from this percent of the schema limit. Whole number 0 to 100, default 80, 0 turns it off, 100 never warns. |
| `--cedar-validate` | none | Run `cedar validate` on the merged result. |
| `--cedar-path` | file | The Cedar CLI binary. Default: `cedar` on `PATH`. |
| `-h`, `--help` | none | Show the help. |
The limits are explained in [Profiles and Limits](profiles.md). A repeated scalar option uses the last value. An empty value and positional arguments are usage errors.
## Combining the command line and the config file
- A command-line value overrides the config value.
- `--input` and `--exclude` replace the config lists. They are not added to them.
- `sources` come only from the config file.
- `--cedar-validate` can only switch validation on. `cedar.validate: true` in the config cannot be switched off from the command line.
- Relative paths in the config resolve against the folder of the config file. Relative paths on the command line resolve against the current directory. There is no `~` expansion.
## Where the outputs go
At least one output must be configured, or the tool exits with 2. For each of the schema, the policies and the report, the first of these that is set decides the path:
1. the explicit option (`--schema-out`, `--policies-out`, `--report-out`)
2. `--output-dir` with the default file name (`merged.cedarschema.json`, `merged.cedarpolicies.json`, `merge-report.json`)
3. the explicit config key (`output.schema`, `output.policies`, `output.report`)
4. `output.directory` of the config with the default file name
The put-schema file has no default. It is written only with `--put-schema-out` or `output.putSchema`. Two outputs that resolve to the same path are a usage error. Parent folders are created.
Files are written to `<name>.<guid>.tmp` next to the target first, and moved into place only when every file has been written. If any write fails, the temporary files are deleted and nothing of this run is left. Files from earlier runs are never deleted, so a failed run can leave the files of an older run in the output folder. Treat the exit code, not the presence of a file, as the result.
## The config file
A strict JSON file. An unknown key, a wrong type, a duplicate key, invalid JSON and a negative limit are usage errors (exit code `2`).
```json
{
  "profile": "verified-permissions",
  "inputs": ["fragments"],
  "sources": [{ "name": "billing", "path": "billing/bin/cedar" }],
  "exclude": ["**/obj/**"],
  "output": {
    "directory": "out",
    "putSchema": "out/put-schema.json"
  },
  "limits": {
    "maxSchemaBytes": 100000,
    "maxNamespaces": 100,
    "maxPolicyBytes": 10000,
    "maxTemplates": 40,
    "maxPolicyNameLength": 145,
    "schemaSizeWarningPercent": 80
  },
  "cedar": { "validate": true }
}
```
| Key | Type | Same as |
|-----|------|---------|
| `profile` | string | `--profile` |
| `inputs` | array of strings | `--input` |
| `sources` | array of `{ "name", "path" }`, both required | none. A named folder with exactly one source. See [Inputs and Source Names](inputs.md#config-sources). |
| `exclude` | array of strings | `--exclude` |
| `output.directory` | string | `--output-dir` |
| `output.schema`, `output.policies`, `output.report`, `output.putSchema` | string | `--schema-out`, `--policies-out`, `--report-out`, `--put-schema-out` |
| `limits.maxSchemaBytes`, `limits.maxNamespaces`, `limits.maxPolicyBytes`, `limits.maxTemplates`, `limits.maxPolicyNameLength` | whole number >= 0 | `--max-schema-bytes`, `--max-namespaces`, `--max-policy-bytes`, `--max-templates`, `--max-policy-name-length` |
| `limits.schemaSizeWarningPercent` | whole number 0 to 100 | `--schema-size-warning-percent` |
| `cedar.validate` | boolean | `--cedar-validate` |
| `cedar.path` | string | `--cedar-path` |
## Exit codes
| Code | Meaning | What is written |
|------|---------|-----------------|
| `0` | The merge succeeded. Warnings are allowed. | All configured outputs. |
| `1` | The merge found errors: load, conflict, unresolved reference or stub, profile limit, Cedar validation. | Only the report, and only when a report path is configured. Never the schema, policies or put-schema file. |
| `2` | Usage or I/O error: bad option or config, missing input folder, no sources found, duplicate source names, a config source folder with more or less than one source, no output configured, unreadable or unwritable file, `--cedar-validate` without a binary. | Nothing. |
"No sources found" is exit code 2 unless a layout diagnostic (`CEDARM002`, `CEDARM003`) explains why a folder holds no complete source. Those are reported with exit code 1, and the complete sources are still merged, so the report holds every error.
## Console output
Diagnostics go to stderr, one per line, all of them and also on success (warnings):
```text
error CEDARM020: The stub 'Identity::Tenant' of source 'billing' has no definition: no source defines the entity type 'Identity::Tenant'. [sources: billing] [path: /Identity/entityTypes/Tenant]
```
A success prints one line to stdout:
```text
Merge succeeded: sources 2, namespaces 2, entity types 4, common types 3, actions 3, policies 5, warnings 0.
```
A usage or I/O error prints `error: <message>` on stderr, without a code.
## The report
The report is written on exit code 0 and, when a report path is configured, on exit code 1. It has no timestamp, no version and no absolute path.
```json
{
  "formatVersion": 1,
  "profile": "verified-permissions",
  "succeeded": true,
  "sources": [
    {
      "name": "identity",
      "assembly": "Identity",
      "schemaFile": "identity/Identity.cedarschema.json",
      "externalsFile": "identity/Identity.cedarexternals.json",
      "policiesFile": null
    }
  ],
  "counts": {
    "sources": 1,
    "namespaces": 1,
    "entityTypes": 2,
    "commonTypes": 0,
    "actions": 0,
    "policies": 0,
    "templates": 0,
    "schemaBytes": 420,
    "errors": 0,
    "warnings": 0
  },
  "diagnostics": []
}
```
- File paths are relative to the input folder that holds them, with `/`. Two input folders with equal relative paths give equal paths here, and the source name tells them apart. A missing file or assembly is `null`.
- A diagnostic has `code`, `severity` (`error` or `warning`), `message`, `sources` and `path` (a JSON Pointer or `null`). Diagnostics are sorted by code, then path, then sources, then message.
- The item counts and `schemaBytes` are computed only when the load, combine, reference, stub and policy stages passed. They are 0 on an earlier failure.
## The merged policy manifest
```json
{
  "formatVersion": 1,
  "policies": [
    {
      "name": "DelegatedRead",
      "kind": "template",
      "statement": "permit (\n    principal == ?principal,\n    action == Billing::Action::\"readInvoice\",\n    resource == ?resource\n);",
      "sources": [
        "billing"
      ]
    }
  ]
}
```
Policies are sorted by name. A policy that several sources declare identically appears once with all their names in `sources`. `description` follows `kind` when a policy has one.
## The put-schema file
`--put-schema-out` writes the input of `aws verifiedpermissions put-schema --definition file://...`: an object with the compact merged schema as an escaped string.
```json
{
  "cedarJson": "{\"Identity\":{\"actions\":{},\"entityTypes\":{}}}"
}
```
The string is the same text that `CEDARM031` measures. See [CI Recipe](ci-recipe.md).
## Validating with the Cedar CLI
`--cedar-validate` runs `cedar validate --schema <file> --schema-format json --policies <file>` on the merged result, after a successful merge. The tool writes the schema and the policy statements to a temporary folder and deletes it afterwards. A non-zero exit of the Cedar CLI is `CEDARM040` with its output in the message, and the run exits with 1.
- `--cedar-path` or `cedar.path`: a value with `/` or `\` is a file path and must exist. A bare name is looked up on `PATH` (`.exe` is added on Windows). A missing binary is a usage error (exit code 2) and nothing is written.
- Install the Cedar CLI with `cargo install cedar-policy-cli`.
- The tool sets no timeout for the Cedar CLI.
