---
title: "Profiles and Limits"
category: "merge"
order: 33
keywords: ["profile", "target profile", "verified-permissions", "limits", "maxSchemaBytes", "maxNamespaces", "maxPolicyBytes", "maxTemplates", "ITargetProfile", "CEDARM031", "CEDARM032", "CEDARM033", "CEDARM034", "template"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Profiles and Limits
# Profiles and Limits
A target profile checks the merged result against what a deployment target accepts. It runs after the merge rules, and only when they found no error. The tool has one profile today, `verified-permissions`, which is the default and the only value of `--profile`. A library caller can pass its own [`ITargetProfile`](library.md#a-custom-target-profile).
## Verified Permissions limits
| Code | Check | Default limit | Option | Config key |
|------|-------|---------------|--------|------------|
| `CEDARM030` | A schema namespace or the `namespace` member of an externals or policy file is empty | none | none | none |
| `CEDARM031` | Size of the merged schema in UTF-8 bytes, written compact (keys sorted, no whitespace) | 100000 | `--max-schema-bytes` | `limits.maxSchemaBytes` |
| `CEDARM032` | Number of top-level namespaces of the merged schema | 100 | `--max-namespaces` | `limits.maxNamespaces` |
| `CEDARM033` | Size of one merged policy statement in UTF-8 bytes (one diagnostic per policy) | 10000 | `--max-policy-bytes` | `limits.maxPolicyBytes` |
| `CEDARM034` | Number of merged policies of kind `template` | 40 | `--max-templates` | `limits.maxTemplates` |
A comparison is "strictly greater than", so a value exactly at the limit passes. The size of the schema is measured on the compact form of the merged schema, not on the pretty output file and not on the put-schema wrapper.
The defaults are the values that the tool knows. They are not read from Verified Permissions, and the tool cannot know whether AWS changes them.
## Changing a limit
A limit is a whole number of 0 or more. A negative or non-numeric value is a usage error (exit code `2`). A limit of 0 always fails when the thing exists.
```bash
cedar-merge merge --input fragments --output-dir merged --max-schema-bytes 120000 --max-templates 50
```
The same in a config file:
```json
{
  "inputs": ["fragments"],
  "output": { "directory": "merged" },
  "limits": { "maxSchemaBytes": 120000, "maxTemplates": 50 }
}
```
A command-line value overrides the config value. See [Command-Line Reference](cli.md).
## What is not checked
- **A template with an unconstrained principal or resource is not checked.** The check needs a Cedar parser, and the merge tool does not parse policy text. It is not implemented. The Cedar CLI (`--cedar-validate`) and Amazon Verified Permissions are the checks for it.
- Whether Verified Permissions accepts the merged schema is not checked beyond the limits above. The output has not been put to Verified Permissions.
- The Cedar CLI validates schema and policies together (`--cedar-validate`), but it only runs when the Cedar CLI is installed. See [Command-Line Reference](cli.md#validating-with-the-cedar-cli).
