---
title: "Profiles and Limits"
category: "merge"
order: 33
keywords: ["profile", "target profile", "verified-permissions", "limits", "maxSchemaBytes", "maxNamespaces", "maxPolicyBytes", "maxTemplates", "maxPolicyNameLength", "schemaSizeWarningPercent", "policy name", "ITargetProfile", "CEDARM031", "CEDARM032", "CEDARM033", "CEDARM034", "CEDARM035", "CEDARM102", "template"]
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
| `CEDARM035` | Length of a merged policy name in characters (one diagnostic per policy, together with the character check below) | 145 | `--max-policy-name-length` | `limits.maxPolicyNameLength` |
| `CEDARM102` | Warning, not an error: the compact schema size is at or above this percentage of `maxSchemaBytes` and not above it | 80 | `--schema-size-warning-percent` | `limits.schemaSizeWarningPercent` |

A comparison is "strictly greater than", so a value exactly at the limit passes. The size of the schema is measured on the compact form of the merged schema, not on the pretty output file and not on the put-schema wrapper.
The size warning `CEDARM102` uses the same byte count as `CEDARM031`. It is reported when the percentage is from 1 to 99, `size * 100 >= maxSchemaBytes * percent` (whole-number arithmetic, no rounding) and the size is not above the limit. The percentage is a whole number from 0 to 100. `0` turns the warning off, and a value over 100 is a usage error in the tool (exit 2). The threshold follows `--max-schema-bytes`. At `100` or more the warning never appears: a schema of exactly the limit passes without a warning, and above the limit `CEDARM031` is the error. When `CEDARM031` fires, the warning is not reported. The warning does not change the exit code.

The defaults are the values that the tool knows. They are not read from Verified Permissions, and the tool cannot know whether AWS changes them.
## Policy names
Verified Permissions takes the policy name as the `name` of `create-policy` and `create-policy-template`. The service requires the value to start with `name/`, and the manifest name is sent as `name/<manifest name>`. According to the API reference the value matches `[a-zA-Z0-9-/_]*` and has at most 150 characters. The profile checks the name of every policy in the merged manifest, static and template, after the merge. A policy that several sources declare identically is checked once, and the diagnostic names all of its sources.
`CEDARM035` is reported for a policy when its name:
- contains a character outside `a-z`, `A-Z`, `0-9`, `-`, `/` and `_`. A space, a dot, a colon and any non-ASCII letter are outside. The message lists each offending character once, in order of appearance, with its code point (for example `' ' (U+0020)`).
- is longer than `--max-policy-name-length` characters. The default is 145, which is 150 minus the 5 characters of `name/`. It is conservative, because it is not known whether the service counts the prefix toward the 150. A name of exactly the limit passes. The length is the number of UTF-16 code units of the name.
A name that breaks both rules is one diagnostic with both reasons. The sources are the sources of the policy and the path is `/policies/<name>`. The characters of `name/` are not part of the manifest name and are not checked.
The pattern and the length are from the API reference. The run against the real service ([Verify with Verified Permissions](verify-with-verified-permissions.md)) confirmed the `name/` prefix and the uniqueness of the name, and did not try a name outside the pattern or at the length limit. Whether the same pattern and length apply to the names of policy templates is not verified: the manual run showed that templates accept the same `name/` form, and the check treats them like static policies.
## Changing a limit
A limit is a whole number of 0 or more. A negative or non-numeric value is a usage error (exit code `2`). A limit of 0 always fails when the thing exists.
```bash
cedar-merge merge --input fragments --output-dir merged --max-schema-bytes 120000 --max-templates 50 --max-policy-name-length 120
```
The same in a config file:
```json
{
  "inputs": ["fragments"],
  "output": { "directory": "merged" },
  "limits": { "maxSchemaBytes": 120000, "maxTemplates": 50, "maxPolicyNameLength": 120 }
}
```
A command-line value overrides the config value. See [Command-Line Reference](cli.md).
## What is not checked
- **A template with an unconstrained principal or resource is not checked.** The check needs a Cedar parser, and the merge tool does not parse policy text. It is not implemented. The Cedar CLI (`--cedar-validate`) and Amazon Verified Permissions are the checks for it.
- Whether Verified Permissions accepts the merged schema is not checked beyond the limits above. The output has not been put to Verified Permissions.
- The Cedar CLI validates schema and policies together (`--cedar-validate`), but it only runs when the Cedar CLI is installed. See [Command-Line Reference](cli.md#validating-with-the-cedar-cli).
