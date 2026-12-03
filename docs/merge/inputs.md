---
title: "Inputs and Source Names"
category: "merge"
order: 31
keywords: ["merge", "inputs", "source", "source name", "exclude", "glob", "formatVersion", "assembly", "cedarschema.json", "cedarexternals.json", "cedarpolicies.json"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Inputs and Source Names
# Inputs and Source Names
The merge reads **sources**. A source is the set of files of one project that the build task wrote.
## The files of a source
| File | Required | Content |
|------|----------|---------|
| `<stem>.cedarschema.json` | yes | The schema fragment. |
| `<stem>.cedarexternals.json` | yes | The references to types that other projects define. |
| `<stem>.cedarpolicies.json` | no | The policy manifest. Present only when the project has policies. |
`<stem>` is the `AssemblyName` of the project. The three files must be in the same folder and have the same stem. A schema without an externals file is `CEDARM002`. An externals or policies file without a schema file is `CEDARM003`. Other files in the folder are ignored without a warning.
## Folder input
`--input <folder>` (or `inputs` in the config) names a folder. The tool searches it recursively for `*.cedarschema.json`, `*.cedarexternals.json` and `*.cedarpolicies.json` and groups the files by directory and stem. The option is repeatable.
```text
fragments/
  billing/
    Billing.cedarschema.json
    Billing.cedarexternals.json
    Billing.cedarpolicies.json
  identity/
    Identity.cedarschema.json
    Identity.cedarexternals.json
```
## Source names
The name of a source appears in every diagnostic, in the report and in the `sources` of a merged policy. It is built from the location of the files:
| Location of the files | Source name |
|-----------------------|-------------|
| `fragments/billing/Billing.*.json` | `billing` |
| `fragments/team/billing/Billing.*.json` | `team/billing` |
| `fragments/Billing.*.json` (directly in the input folder) | `Billing` (the file stem) |
The name is the folder of the files relative to the input folder, with `/` as separator. Files directly in the input folder use the stem. A config entry under `sources` sets the name explicitly.
Names must be unique. Two sources with the same name (for example two input folders that both have a `billing` subfolder) are a usage error, exit code `2`, and the tool lists all duplicates. Sources are processed in ordinal order of their name, so the output and the order of the diagnostics never depend on the order in which the files were found.
A file that is reached twice (for example once through `inputs` and once through `sources`) is used once. The config source gives the name.
## Config sources
A config file can name a source folder explicitly:
```json
{
  "sources": [
    { "name": "billing", "path": "billing/bin/cedar" }
  ]
}
```
The `path` is a folder that is searched recursively and must hold exactly one source. More than one source, or none, is a usage error (exit code `2`). Relative paths in a config file resolve against the folder of the config file. See [Command-Line Reference](cli.md#the-config-file).
## Excluding files
`--exclude <glob>` (or `exclude` in the config) skips files whose path relative to the input folder matches the pattern. The option is repeatable and applies to every input folder and config source folder.
| Pattern part | Matches |
|--------------|---------|
| `*` | Any characters inside one path segment |
| `?` | One character inside one path segment |
| `**` as a whole segment | Zero or more path segments |
Matching is case-sensitive and uses `/` as the separator. `*.json` matches only files directly in the input folder. Use `**/obj/**` for files at any depth.
Exclusion runs before the files are grouped. Excluding only one file of a source leaves an unpaired file, which is `CEDARM002` or `CEDARM003`. Exclude all files of a source, for example with `**/Legacy.*.json`.
## The `formatVersion` and `assembly` members
The externals file and the policy manifest start with two members that the generator writes:
```json
{
  "formatVersion": 1,
  "assembly": "Billing",
  "namespace": "Billing",
  "externalTypes": []
}
```
- `formatVersion` is the number `1`. Any other value, or a missing member, is `CEDARM004`. A string `"1"`, `1.0` and `true` count as wrong too. The merge reads no further member of a file with a bad `formatVersion`.
- `assembly` is the name of the compilation that wrote the file. The merge compares it with the stem of the file name and reports `CEDARM101` (a warning) when they differ, which usually means a renamed file. The check is skipped when the member is absent.
- The schema file has neither member. It is a plain Cedar JSON schema.
There is no package version in any file.
## Layout checks
Each file must have the layout that the generator writes, or the file is `CEDARM005` with a JSON Pointer to the member:
- The schema is an object of namespaces. Each namespace and each of its members is an object, and the items of `commonTypes`, `entityTypes` and `actions` are objects.
- The externals file and the manifest are objects with a string `namespace`. `externalTypes` and `policies` are arrays. Entries have a string `name`. A policy also has `kind`, `statement` and an optional string `description`. `attributes` of an external type is an object of objects.
Invalid JSON is `CEDARM001`. Duplicate member names, comments and trailing commas are invalid JSON for the merge.
