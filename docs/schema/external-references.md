---
title: "External References"
category: "schema"
order: 13
keywords: ["MemberOf", "CedarExternal", "stub", "external types", "cedarexternals.json", "merge", "formatVersion", "assembly"]
---
[Documentation](../README.md) > [Cedar Schema](README.md) > External References
# External References
A project often needs a type that another project defines, for example `Identity::Tenant` as the parent of an invoice. The generator emits a reference to that type and never a definition. The owner's build defines it.

## `MemberOf` is declared on the child
`MemberOf` on `[CedarEntity]` becomes `memberOfTypes` of the child. The parent knows nothing about its children, and it does not have to exist as a C# type in the project. `MemberOf` takes a single parent. It accepts two forms.

### A stub class
`[CedarExternal("Identity::Tenant")]` marks an empty marker class that names a type defined elsewhere. `MemberOf = typeof(TenantRef)` points at it.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::Tenant")]
public sealed class TenantRef;

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

The schema gets `"memberOfTypes": ["Identity::Tenant"]` on `Billing::Invoice` and no `Identity::Tenant` entry. A `typeof(...)` can also name a local `[CedarEntity]`. The name of a stub is used as written. The generator does not check it.

### A string
The escape hatch is the fully qualified name as a string: at least two segments separated by `::`, and each segment a C# style identifier. Anything else is [CEDAR005](diagnostics.md#cedar005).

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity(MemberOf = "Identity::Tenant")]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

`typeof(...)` of a Cedar type in a referenced assembly is also CEDAR005. The generator does not read Cedar type attributes (`[CedarEntity]`, `[CedarRecord]`, `[CedarExternal]`) of other assemblies. It reads `[CedarEnum]`, and the `[CedarAttribute]` properties of base classes of other assemblies ([Base classes from a library](declaring-entities.md#base-classes-from-a-library)). A stub is the way to name such a type.

## A stub with a shape
A stub can declare properties with `[CedarAttribute]`. They describe what this project relies on. The stub is still a reference, so it never conflicts with the owner, and different projects can stub different subsets of one type. The merge tool checks each property against the owner's definition (name, type and presence) and reports `CEDARM021` on a mismatch. See [Merge Rules](../merge/merge-rules.md#stubs).

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";
}

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

## Entity-valued attributes
A property typed as a stub or as a local entity is an `Entity` reference. The attribute has no string form, so a type name written as text works for `MemberOf` only.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef;

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public UserRef Owner { get; set; } = new();   // {"type": "Entity", "name": "Identity::User"}
}
```

## Constants for stubs
Each stub also gets a constant in `CedarTypeNames.Entities`, named like the stub with `::` replaced by `_`: `Identity::User` is `CedarTypeNames.Entities.Identity_User`, with the value `Identity::User`. See [Generated type names](declaring-entities.md#generated-type-names).
## The externals file
`ExternalsJson` starts with `formatVersion` (the number `1`) and `assembly` (the name of the compilation that wrote it), then the `namespace`. It lists every reference of the project, one entry per stub plus one per distinct `MemberOf` string that no stub names. `attributes` appears only when the stub declares properties. Entries are sorted by name.

```json
{
  "formatVersion": 1,
  "assembly": "Billing",
  "namespace": "Billing",
  "externalTypes": [
    {
      "name": "Identity::Tenant",
      "attributes": {
        "Plan": {
          "type": "String"
        }
      }
    }
  ]
}
```

A project with only stubs and a namespace emits a schema with empty `entityTypes`. It contributes nothing to the merged schema.

## Resolving references with the merge tool
A reference stays unresolved in the fragment of one project, and `cedar validate` on it alone reports `failed to resolve type: Identity::Tenant`. The [merge tool](../merge/README.md) reads the fragments of all projects, including the owner's, and resolves them:
```bash
cedar-merge merge --input fragments --output-dir merged --cedar-validate
```
- A stub whose type no source defines is `CEDARM020`. A stub attribute that the owner's definition lacks, or defines with another type or `required` flag, is `CEDARM021`. See [Merge Rules](../merge/merge-rules.md#stubs).
- Two fragments that define one type differently are `CEDARM010`. Identical definitions collapse into one. See [Merge Rules](../merge/merge-rules.md#combining-schemas).
- The owner can be a project of this solution or a hand-written schema. `tests/fixtures/cedar/identity/` is a hand-written owner fragment, with an externals file that has no entries.
