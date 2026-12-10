---
title: "Merge Diagnostics"
category: "merge"
order: 37
keywords: ["diagnostics", "CEDARM001", "CEDARM002", "CEDARM003", "CEDARM004", "CEDARM005", "CEDARM010", "CEDARM011", "CEDARM020", "CEDARM021", "CEDARM022", "CEDARM030", "CEDARM031", "CEDARM032", "CEDARM033", "CEDARM034", "CEDARM035", "CEDARM040", "CEDARM101", "CEDARM102", "errors"]
---
[Documentation](../README.md) > [Merge Tool](README.md) > Diagnostics
# Merge Diagnostics
The merge reports its findings as diagnostics with a code starting with `CEDARM`. They are in the console output, in the report and in `MergeResult.Diagnostics`. The `CEDAR001` to `CEDAR013` codes of the source generator are on [another page](../schema/diagnostics.md).
Every diagnostic has a severity, a message, the names of the sources involved and, when it applies, a JSON Pointer `path` into the merged schema, the source file or the manifest (`~0` and `~1` escaped). All codes are errors except `CEDARM101`, which is a warning. Any error exits the tool with code 1. The constants are in `MergeCodes`.
| Code | Severity | Title |
|------|----------|-------|
| [CEDARM001](#cedarm001) | error | A file is not valid JSON |
| [CEDARM002](#cedarm002) | error | Externals file is missing |
| [CEDARM003](#cedarm003) | error | Schema file is missing |
| [CEDARM004](#cedarm004) | error | Unsupported `formatVersion` |
| [CEDARM005](#cedarm005) | error | Unexpected file layout |
| [CEDARM010](#cedarm010) | error | Schema item is defined differently |
| [CEDARM011](#cedarm011) | error | Policy is defined differently |
| [CEDARM020](#cedarm020) | error | Stub has no definition |
| [CEDARM021](#cedarm021) | error | Stub attribute does not match the definition |
| [CEDARM022](#cedarm022) | error | Reference does not resolve |
| [CEDARM030](#cedarm030) | error | Namespace is empty |
| [CEDARM031](#cedarm031) | error | Merged schema is too large |
| [CEDARM032](#cedarm032) | error | Too many namespaces |
| [CEDARM033](#cedarm033) | error | Policy statement is too large |
| [CEDARM034](#cedarm034) | error | Too many policy templates |
| [CEDARM035](#cedarm035) | error | Policy name is not accepted |
| [CEDARM040](#cedarm040) | error | `cedar validate` failed |
| [CEDARM101](#cedarm101) | warning | File was written for another assembly |
| [CEDARM102](#cedarm102) | warning | Merged schema is near the size limit |
## CEDARM001
**A file is not valid JSON.** The message names the file and the parser error. Comments, trailing commas and duplicate member names are invalid. The merge stops after the load stage and reports every file that failed.
Fix: regenerate the file with a build. Do not edit the generated files by hand.
## CEDARM002
**Externals file is missing.** A folder holds `<stem>.cedarschema.json` and no `<stem>.cedarexternals.json`. The path is not set, and the message names the file it found and the one it did not find. The incomplete source is not merged.
Fix: copy all files of the project, not only the schema. Check `--exclude` patterns that match only one of the files.
## CEDARM003
**Schema file is missing.** A folder holds an externals file or a policy manifest and no schema file with the same stem.
Fix: copy the schema file of the project too, or remove the stray file. Check `--exclude` patterns.
## CEDARM004
**Unsupported `formatVersion`.** The externals file or the policy manifest has no `formatVersion` member or a value other than the number `1`. The path is `/formatVersion`. A string `"1"`, `1.0` and `true` count as wrong.
Fix: a file without `formatVersion` was written by an older build of `Oproto.Cedar`. Rebuild the project with a current package. A value above 1 was written by a newer `Oproto.Cedar` than this tool: use a newer tool.
## CEDARM005
**Unexpected file layout.** A file is valid JSON but has not the layout of a generated file. The message says what is wrong and the path points to the member, for example `/policies/2/kind`. Examples: a namespace that is not an object, an externals entry without `name`, a policy `kind` that is neither `static` nor `template`, an `assembly` that is not a string.
Fix: regenerate the file. If a build tool changed it, remove the change.
## CEDARM010
**Schema item is defined differently.** Two sources define the same item (a common type, an entity type or an action) of the same namespace, and the definitions are not structurally equal. The sources are the first owner and the later source. The path is `/<namespace>/<section>/<item>`. The first definition is kept for the later stages.
Fix: let one project own the type and reference it from the others with `[CedarExternal]`. If both must declare it, make the declarations identical. See [Merge Rules](merge-rules.md#combining-schemas).
## CEDARM011
**Policy is defined differently.** Two sources declare a policy with the same name and a different `kind`, `statement` or `description`. The path is `/policies/<name>`.
Fix: rename one policy with `[CedarPolicy(Name = "...")]`, or make the declarations identical if they are meant to be one policy.
## CEDARM020
**Stub has no definition.** An externals entry (a `[CedarExternal]` stub or a `MemberOf` string) names an entity type that no source defines. The source is the one that declares the stub. The path is where the definition is expected, for example `/Identity/entityTypes/Tenant`.
Fix: add the fragment of the owning project to the input. If the fragment is there, check the spelling of the namespace and the name in `[CedarExternal("Identity::Tenant")]`. The name must be qualified.
## CEDARM021
**Stub attribute does not match the definition.** A stub declares an attribute that the owner's entity type does not define, or defines with another type or another `required` flag. The sources are the stub's source and the owners. The path points to the attribute, for example `/Identity/entityTypes/Tenant/shape/attributes/Plan`. The message says which of the three it is.
Fix: change the stub to match the owner, or ask the owner to add the attribute. A stub may declare fewer attributes than the owner. See [Merge Rules](merge-rules.md#stubs).
## CEDARM022
**Reference does not resolve.** A `memberOfTypes` entry, a principal or resource type of an action, an `Entity` or `EntityOrCommon` reference or a bare type name in a shape, a tag type, a common type or a context names a type that the combined schema does not define. The sources are the owners of the item that contains the reference. The path points to the reference, for example `/Billing/entityTypes/Invoice/memberOfTypes/0`.
Fix: add the fragment that defines the type, or correct the name. A name without `::` is looked up in the namespace of the reference only.
## CEDARM030
**Namespace is empty.** The schema has a namespace with an empty name (path `/`), or an externals file or manifest has an empty `namespace` member (path `/namespace`). Verified Permissions does not accept an empty namespace.
Fix: declare `[assembly: CedarNamespace("...")]` with a non-empty name.
## CEDARM031
**Merged schema is too large.** The merged schema, written without whitespace, is larger than `--max-schema-bytes` (default 100000 bytes). The message has the size and the limit. The sources are all sources, and there is no path.
Fix: remove unused types, or raise the limit when your target accepts more. See [Profiles and Limits](profiles.md).
## CEDARM032
**Too many namespaces.** The merged schema has more top-level namespaces than `--max-namespaces` (default 100).
Fix: combine projects into fewer namespaces, or raise the limit.
## CEDARM033
**Policy statement is too large.** One merged policy statement is larger than `--max-policy-bytes` (default 10000 UTF-8 bytes). One diagnostic is reported per policy, with the path `/policies/<name>`.
Fix: split the policy, or raise the limit.
## CEDARM034
**Too many policy templates.** The merged manifest has more policies of kind `template` than `--max-templates` (default 40). The sources are the sources of the templates and the path is `/policies`.
Fix: reduce the number of templates, or raise the limit.
## CEDARM035
**Policy name is not accepted.** A policy of the merged manifest, static or template, has a name with a character outside `a-z A-Z 0-9 - / _`, or a name longer than `--max-policy-name-length` characters (default 145). Verified Permissions takes the name as `name/<name>` and, according to its API reference, accepts `[a-zA-Z0-9-/_]*` with at most 150 characters. One diagnostic is reported per policy, with the characters that are not allowed (each once, with its code point) and the length when it is above the limit. The sources are the sources of the policy and the path is `/policies/<name>`. A policy that several sources declare identically is checked once.
Fix: rename the policy with `[CedarPolicy(Name = "...")]` or rename the member. Names that use `/` for grouping, for example `billing/read-invoices`, are allowed. Raise the limit only when you know the service accepts longer names. See [Profiles and Limits](profiles.md#policy-names).
## CEDARM040
**`cedar validate` failed.** The Cedar CLI, started with `--cedar-validate`, exited with a non-zero code. The message holds the exit code and the trimmed output of the CLI. It has no source and no path. The temporary folder is shown as `<temp>`.
Fix: read the message. Typical causes are a policy that does not fit the schema and a type that the Cedar CLI rejects. Reproduce it by running `cedar validate` on the merged files.
## CEDARM101
**File was written for another assembly.** The `assembly` member of an externals file or manifest differs from the stem of its file name. This is a warning and does not change the exit code. It usually means that someone renamed the file. The path is `/assembly`.
Fix: restore the file name, or ignore the warning if the rename is intended. The check is skipped when the member is absent, and for a source that has no file name.
## CEDARM102
**Merged schema is near the size limit.** The compact UTF-8 size of the merged schema, the number that `CEDARM031` uses, is at or above `--schema-size-warning-percent` (default 80) of `--max-schema-bytes` and is not above the limit. This is a warning and does not change the exit code. The message holds the size in bytes, the share of the limit with one decimal, the limit and the threshold in bytes. It has no path and lists the sources of the schema. It is not reported together with `CEDARM031`, `0` turns it off, and a value of 100 never warns.

Fix: reduce the schema, or plan for the limit before it fails. See [Profiles and Limits](profiles.md#verified-permissions-limits).
