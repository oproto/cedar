# Oproto.Cedar API Reference
# Updated 2026-12-02
Compact reference for the Cedar schema API of Oproto.Cedar. Only the schema side exists. Actions, policies, the merge tool, target profiles, `TimeOnly` and `Dictionary` are not implemented, so do not generate code for them.

All types are in the namespace `Oproto.Cedar`. The generator ships inside the `Oproto.Cedar` package and runs at build time. It emits `Oproto.Cedar.Generated.CedarFragment`.

## Setup

```csharp
using Oproto.Cedar;

// Once per project. Required when the project declares a Cedar type. No fallback to the C# namespace.
[assembly: CedarNamespace("Billing")]
```

## Entities and attributes

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice
{
    [CedarAttribute] public Guid Id { get; set; }                       // String
    [CedarAttribute] public decimal Total { get; set; }                 // decimal
    [CedarAttribute] public DateTimeOffset DueDate { get; set; }        // datetime
    [CedarAttribute] public InvoiceStatus Status { get; set; }          // String (from CedarEnum)
    [CedarAttribute] public string? Notes { get; set; }                 // optional
    [CedarAttribute] public string[] Tags { get; set; } = [];           // Set<String>
    [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
    public string CustomerTaxId { get; set; } = "";                     // not marked, not exported
}

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarRecord]
public class BillingAddress
{
    [CedarAttribute] public string City { get; set; } = "";
    [CedarAttribute] public string Country { get; set; } = "";
}

[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";
}
```

## Attribute reference

| Attribute | Targets | Members |
|-----------|---------|---------|
| `CedarNamespace(string name)` | assembly, once | `Name` |
| `CedarEntity` | class, struct | `object? MemberOf` (`typeof(X)` or a qualified string), `Type? From` |
| `CedarAttribute` | property | `string? Name`, `CedarType Type`, `CedarPresence Presence` |
| `CedarEnum(CedarEnumRepresentation)` | enum | `Representation` (`String` or `Long`) |
| `CedarRecord` | class, struct | none. Emits a common type |
| `CedarExternal(string name)` | class, struct | `Name`. A stub with a qualified Cedar name |

`CedarType`: `Inferred` (default), `String`, `Long`, `Boolean`, `Decimal`, `Datetime`, `Duration`, `IpAddr`. `CedarPresence`: `Inferred` (default), `Required`, `Optional`.

## Rules
- Properties are opt-in: only `[CedarAttribute]` properties declared on the class itself are exported. Static properties and indexers never are.
- The Cedar attribute name is the C# property name. `Name` overrides it.
- The Cedar type name is the C# simple name. Entities, records and stubs share one name space per project.
- `MemberOf` is declared on the child. It takes one parent, a `typeof(...)` of a local entity or stub, or a qualified string such as `"Identity::Tenant"`.
- A stub emits a reference and no definition. A stub with `[CedarAttribute]` properties declares the shape this project relies on.
- A property typed as an entity or stub class is an `Entity` reference. A `[CedarRecord]` class is a common type reference. Any other class of the project is an inline `Record`. It needs at least one `[CedarAttribute]` property (`CEDAR007`), or `[CedarRecord]` for an empty record.
- Nullable (`int?`, `string?`) means optional. `Presence` overrides it. `Type` replaces the whole inferred type.
- `From = typeof(Model)` checks at compile time that each marked property exists on the model with the same type (`CEDAR004`).
- An enum needs `[CedarEnum]` (`CEDAR003`). It is read from any assembly.

## Type mapping

| .NET | Cedar |
|------|-------|
| `string`, `Guid`, `char`, `Ulid` | `String` |
| `bool` | `Boolean` |
| `int`, `long`, `short`, `byte`, `uint` | `Long` |
| `decimal` | `decimal` (at most 4 fractional digits, not enforced) |
| `DateTime`, `DateTimeOffset`, `DateOnly` | `datetime` |
| `TimeSpan` | `duration` |
| `System.Net.IPAddress` | `ipaddr` |
| arrays, `List<T>`, `HashSet<T>`, `IEnumerable<T>` | `Set<T>` |
| enum | `String` or `Long`, from `[CedarEnum]` |
| `ulong`, `float`, `double`, `sbyte`, `ushort`, `nint`, `object`, `TimeOnly`, dictionaries | `CEDAR002` |

## Generated output

```csharp
using Oproto.Cedar;
using Oproto.Cedar.Generated;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}

// CedarFragment is internal static, with only const string members.
var cedarNamespace = CedarFragment.Namespace;   // "Billing"
var schema = CedarFragment.SchemaJson;          // Cedar JSON schema, no trailing newline
var externals = CedarFragment.ExternalsJson;    // references to types that other projects define
```

The build task in the `Oproto.Cedar` package (`build/Oproto.Cedar.targets`) reads these constants from the compiled assembly after `CoreCompile` and writes `<AssemblyName>.cedarschema.json` (`SchemaJson`) and `<AssemblyName>.cedarexternals.json` (`ExternalsJson`) to `bin/cedar/` of the project, each with one trailing `\n`. Do not write the files in code. Only a direct `PackageReference` to `Oproto.Cedar` gets the task. A project without Cedar types writes nothing. The build deletes stale files first. Cedar types without a `CedarFragment` (a `CEDAR` error lowered to a warning or `none`) fail the build with an `Oproto.Cedar:` error.

```xml
<PropertyGroup>
  <GenerateCedarFragment>false</GenerateCedarFragment>                    <!-- default true -->
  <CedarFragmentOutputDirectory>artifacts/cedar</CedarFragmentOutputDirectory> <!-- default $(BaseOutputPath)cedar -->
</PropertyGroup>
```

With `TargetFrameworks`, each framework writes to a subfolder, for example `bin/cedar/net10.0/`.

The schema is `{ "<ns>": { "commonTypes"?, "entityTypes", "actions": {} } }`. `commonTypes` appears only when a `[CedarRecord]` exists. `memberOfTypes` is on the child only. Optional attributes carry `"required": false`.

The externals file is `{ "namespace": ..., "externalTypes": [ { "name": ..., "attributes"?: {...} } ] }`.

## Diagnostics
All are errors. Any error suppresses `CedarFragment`.

| ID | Cause |
|----|-------|
| `CEDAR001` | Cedar types are declared and there is no `[assembly: CedarNamespace(...)]` |
| `CEDAR002` | The attribute type has no Cedar mapping, or a record cycle |
| `CEDAR003` | An enum has no `[CedarEnum]` |
| `CEDAR004` | A property differs from the `From` model |
| `CEDAR005` | `MemberOf` is not a local entity or stub, or not a qualified name |
| `CEDAR006` | A Cedar type name or attribute name is declared twice |
| `CEDAR007` | A local class or struct without a `[CedarAttribute]` property is an attribute type |

## Validate the output
Deep-merge the fragments with `jq -s '.[0] * .[1]' a.cedarschema.json b.cedarschema.json` as a stand-in for the merge tool, then `cedar validate --schema merged.json --schema-format json --policies policies.cedar`. A reference to a type that no fragment defines fails with `failed to resolve type`. `tests/fixtures/cedar/validate.sh` does this for the example.

## Documentation snippets
A `csharp` fence that declares Cedar types needs its own `[assembly: CedarNamespace("...")]`, because the snippet assembly is separate from the fixture assembly. A snippet that uses `Ulid` compiles against a stand-in struct from `tools/docs-validate/Fixtures/default/Ulid.cs`.
