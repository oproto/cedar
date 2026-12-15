# Oproto.Cedar API Reference
# Updated 2026-12-09
Compact reference for the Cedar schema, action and policy API of Oproto.Cedar. `TimeOnly`, `Dictionary`, merge targets other than Verified Permissions, the check for an unconstrained policy template and fetching fragments are not implemented, so do not generate code for them.

`Oproto.Cedar` and `Oproto.Cedar.Merge` target `net8.0` and `net10.0`. `net8.0` is transitional and is removed when .NET 8 is no longer supported in AWS Lambda. The generator output compiles with C# 12, the language version of the .NET 8 SDK.

All types are in the namespace `Oproto.Cedar`. The generator ships inside the `Oproto.Cedar` package and runs at build time. It emits `CedarFragment`, `CedarTypeNames` and, for actions, `CedarActionNames`, all in the namespace `<AssemblyName>.Cedar.Generated` of the project (the examples below use an assembly named `Billing`: `Billing.Cedar.Generated`). The namespace is per assembly, so two Cedar assemblies never declare the same type. `CedarGeneratedNamespace` replaces it (see Generated output).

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
| `CedarActions` | class, struct, enum | `Type? Principal`, `Type? Resource`, `Type[]? Principals`, `Type[]? Resources`, `Type? Context`. Defaults for its actions |
| `CedarAction` | field | `Type? Principal`, `Type? Resource`, `Type[]? Principals`, `Type[]? Resources`, `Type? Context`. Overrides the defaults |
| `CedarPolicy` | field, property, method | `string? Name`, `string? Description` |

`CedarType`: `Inferred` (default), `String`, `Long`, `Boolean`, `Decimal`, `Datetime`, `Duration`, `IpAddr`. `CedarPresence`: `Inferred` (default), `Required`, `Optional`.

## Rules
- Properties are opt-in: only `[CedarAttribute]` instance properties are exported, the ones the type declares and the ones it inherits from base classes of the project or of a referenced assembly. Static properties and indexers never are.
- The Cedar attribute name is the C# property name. `Name` overrides it.
- The Cedar type name is the C# simple name. Entities, records and stubs share one name space per project.
- `MemberOf` is declared on the child. It takes one parent, a `typeof(...)` of a local entity or stub, or a qualified string such as `"Identity::Tenant"`.
- A stub emits a reference and no definition. A stub with `[CedarAttribute]` properties declares the shape this project relies on.
- A property typed as an entity or stub class is an `Entity` reference. A `[CedarRecord]` class is a common type reference. Any other class of the project is an inline `Record`. It needs at least one `[CedarAttribute]` property (`CEDAR007`), or `[CedarRecord]` for an empty record.
- Nullable (`int?`, `string?`) means optional. `Presence` overrides it. `Type` replaces the whole inferred type.
- Base classes are flattened for `[CedarEntity]`, `[CedarRecord]` and inline records: the marked properties of every base class up to `object` are part of the derived shape. The base needs no Cedar attribute (a plain abstract class works). An override counts once. A hiding property with the same attribute name is `CEDAR006`. Interfaces and stubs are not flattened.
- A base class of a referenced assembly (a contracts library) is read from its metadata, like one of the project, with the `Name`, `Type` and `Presence` options. Its marked properties must be scalars, collections of scalars or enums. A property typed as a record, entity or stub of another assembly is `CEDAR013` on the derived type (reading those is deferred). A generic base class with marked properties and a base that does not resolve are `CEDAR013` too. A base without marked properties is fine.
- A library that only declares base classes needs no `[CedarNamespace]`. A library with Cedar types needs one (`CEDAR001`). Its marked `string?` is optional only when the library is compiled with nullable reference types enabled. Only `public` and `protected` members are seen.
- `From = typeof(Model)` checks at compile time that each marked property exists on the model with the same type (`CEDAR004`).
- An enum needs `[CedarEnum]` (`CEDAR003`). It is read from any assembly.

## Shared base class
A base class can also come from a referenced library. The library references `Oproto.Cedar` and needs no `[CedarNamespace]` when it declares no Cedar type. The consumer derives as usual.
```csharp skip
// Contracts.dll: public abstract class CallerContext { [CedarAttribute] public string RequestId { get; set; } = ""; }
[CedarRecord]
public class ReadContext : Contracts.CallerContext { }
```

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

// No Cedar attribute on the base. Its marked properties are copied into each derived record or entity.
public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
}

[CedarRecord]
public class ReadContext : CallerContext { }                     // RequestId

[CedarRecord]
public class ApproveContext : CallerContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }        // MfaPresent, RequestId
}
```

## Actions

An action is a field with `[CedarAction]` in a type with `[CedarActions]`. A `const string` field: the value is the Cedar action name. An enum member: the member name is the Cedar action name.

```csharp
using Oproto.Cedar;
using Billing.Cedar.Generated;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public bool Locked { get; set; }
}

[CedarRecord]
public class RequestContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }
}

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
}

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public enum InvoiceAdminAction
{
    [CedarAction] Void,
}

public static class ActionNames
{
    public const string Read = CedarActionNames.InvoiceActions.Read;   // "readInvoice", generated
}
```

- `Principal` and `Resource` name a `[CedarEntity]` or `[CedarExternal]` type of the project. `Context` names a `[CedarRecord]` of the project. Anything else is `CEDAR008`. A member value wins over the container default.
- `Principals = new[] { typeof(A), typeof(B) }` and `Resources = ...` list several types of one side. Singular and plural on one attribute is `CEDAR008`. A value on the action (singular or plural) replaces the container default for that side. `null`, an empty array and an array of `null` declare nothing. Duplicates are ignored, and `appliesTo` lists the types sorted ordinally.
- A typed policy reads only the attributes of the type that its scope names (`r.Is<T>()`). For an action with several resource types write one policy per type, or raw text. `r.Any()` then `r.Status` is a C# error (`CS1061`).
- The schema gets `"<name>": {"appliesTo": {"principalTypes": [...], "resourceTypes": [...], "context"?: {"type": "<ns>::<Record>"}}}`. A missing principal or resource is an empty array.
- Action names are unique per project, as are the `[CedarActions]` type names (`CEDAR006`). A `[CedarAction]` field outside a `[CedarActions]` type is ignored.
- `CedarActionNames.<Container>.<Member>` is an `internal const string` for each action. A typed policy of the same project references the declared field, not the generated constant.

## Policies

A policy is a member with `[CedarPolicy]`. The name is the member name, or `Name`. Names are unique per project (`CEDAR006`).

```csharp
using System.Collections.Generic;
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
}

[CedarExternal("Identity::Group")]
public sealed class GroupRef { }

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public InvoiceStatus Status { get; set; }
    [CedarAttribute] public string? Notes { get; set; }
}

[CedarRecord]
public class RequestContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }
}

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
}

public static class InvoicePolicies
{
    // Raw Cedar text: a const string. A template when it contains ?principal or ?resource.
    [CedarPolicy(Description = "Delegated read access.")]
    public const string DelegatedRead = """
        permit (principal == ?principal, action == Billing::Action::"readInvoice", resource == ?resource);
        """;

    // Typed form: a static property, or a static parameterless method, with an expression body.
    [CedarPolicy(Name = "finance-can-read-invoices")]
    public static Policy FinanceCanRead => Policy.Permit(
            principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status != InvoiceStatus.Paid);

    [CedarPolicy]
    public static Policy ApproversNeedMfa() => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Approve),
            resource: r => r.Is<Invoice>())
        .When<RequestContext>((p, r, c) => p.Roles.Contains("approver") && c.MfaPresent)
        .Unless((p, r) => Policy.Has(r.Notes) && r.Notes == "hold");
}
```

- Scopes (`Policy.Permit` and `Policy.Forbid` take all three lambdas): principal and resource `Any()`, `Is<T>()`, `In(Policy.Entity<G>("id"))`, `IsIn<T, G>(...)`, `Equals(Policy.Entity<T>("id"))`. Action `Any()`, `Equals(<field or enum member>)`, `In(<fields or enum members>)` (one list, order as written, repeats collapse, `In()` is `CEDAR009`, a non-action is `CEDAR012`). `T` and `G` are `[CedarEntity]` or `[CedarExternal]` types (`CEDAR011`). An action that is not a `[CedarAction]` field is `CEDAR012`.
- `When` and `Unless` each write one `when {}` or `unless {}` clause, in call order. `When<TContext>((p, r, c) => ...)` needs the type written, and reads `c.X` only when the action scope is `Equals(<action with that Context>)` or `In(<actions that all declare that Context>)` (`CEDAR010`).
- Conditions: attribute paths from `p`, `r`, `c` through `[CedarAttribute]` properties of the type, inherited ones included, constants (string, bool, integers, enum members), `==` and `!=` on one kind (string, bool, long, enum, entity), `<` `<=` `>` `>=` on `Long`, `&&`, `||`, `!`, a bare bool attribute, `set.Contains(x)`, `Policy.Has(attribute)` and `Policy.Entity<T>("id")`. An enum needs `[CedarEnum]`. The call `.Contains` on an array needs `using System.Linq;`.
- Anything else, including `decimal`, `datetime`, `ipaddr`, string methods, arithmetic, `?:`, variables, helper methods and `action in Group`, is `CEDAR009`. Write that policy as raw text.
- The manifest has `kind: "template"` for raw text with `?principal` or `?resource`, and `"static"` otherwise. The statements have no annotations.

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
using Billing.Cedar.Generated;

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
// A fourth constant, CedarFragment.PoliciesJson, exists only when the project has a policy.

// CedarTypeNames has the qualified Cedar names: Entities (entities and stubs), CommonTypes (records) and ActionType.
public static class TypeNames
{
    public const string InvoiceType = CedarTypeNames.Entities.Invoice;     // "Billing::Invoice"
    public const string ActionType = CedarTypeNames.ActionType;            // "Billing::Action"
}
```

`CedarTypeNames` is an `internal static class` in the generated namespace. The member of a local type is its C# simple name, and the member of a stub is its declared name with `::` replaced by `_` (`Identity::User` is `Entities.Identity_User`). Members are sorted ordinally and a C# keyword gets `@`. `Entities` needs an entity or a stub, `CommonTypes` needs a record, `ActionType` is always there. It is emitted when the project has an entity, record or stub and no `CEDAR` error. Two equal member names in one nested class, or a member named `Entities` in `Entities` or `CommonTypes` in `CommonTypes`, are `CEDAR006`.

The generated namespace is `<AssemblyName>.Cedar.Generated`. The assembly name is split at each dot, every character that an identifier cannot contain becomes `_`, and a segment that is empty becomes `_`. A segment that starts with a digit or is a C# keyword gets a leading `_` (`My-App` is `My_App.Cedar.Generated`, `Acme.2Go` is `Acme._2Go.Cedar.Generated`). An assembly without a name gets `Cedar.Generated`. The MSBuild property `CedarGeneratedNamespace` replaces the whole namespace for all three classes. It must be dot-separated identifiers, without keyword, digit start, empty segment or `@`, else `CEDAR014`. A test project that sees the internals of two Cedar assemblies uses `Platform.Cedar.Generated.CedarTypeNames` and `Tenants.Cedar.Generated.CedarTypeNames` side by side.

The build task in the `Oproto.Cedar` package (`build/Oproto.Cedar.targets`) finds the `CedarFragment` class by its name in any namespace (more than one is an error), reads these constants from the compiled assembly after `CoreCompile` and writes `<AssemblyName>.cedarschema.json` (`SchemaJson`), `<AssemblyName>.cedarexternals.json` (`ExternalsJson`) and, when the project has policies, `<AssemblyName>.cedarpolicies.json` (`PoliciesJson`) to `bin/cedar/` of the project, each with one trailing `\n`. Do not write the files in code. Only a direct `PackageReference` to `Oproto.Cedar` gets the task. A project without Cedar types writes nothing. The build deletes stale files first. Cedar types, actions or policies without a `CedarFragment` (a `CEDAR` error lowered to a warning or `none`) fail the build with an `Oproto.Cedar:` error.

```xml
<PropertyGroup>
  <GenerateCedarFragment>false</GenerateCedarFragment>                    <!-- default true -->
  <CedarGeneratedNamespace>Billing.Generated</CedarGeneratedNamespace>   <!-- default <AssemblyName>.Cedar.Generated -->
  <CedarFragmentOutputDirectory>artifacts/cedar</CedarFragmentOutputDirectory> <!-- default $(BaseOutputPath)cedar -->
</PropertyGroup>
```

With `TargetFrameworks`, each framework writes to a subfolder, for example `bin/cedar/net10.0/`.

The schema is `{ "<ns>": { "commonTypes"?, "entityTypes", "actions" } }`. `commonTypes` appears only when a `[CedarRecord]` exists. `memberOfTypes` is on the child only. Optional attributes carry `"required": false`.

The externals file is `{ "formatVersion": 1, "assembly": "<compilation name>", "namespace": ..., "externalTypes": [ { "name": ..., "attributes"?: {...} } ] }`. The policy manifest is `{ "formatVersion": 1, "assembly": ..., "namespace": ..., "policies": [ { "name": ..., "kind": "static" | "template", "description"?: ..., "statement": "<Cedar text>" } ] }`, sorted by name.

## Diagnostics
All are errors. Any error suppresses `CedarFragment`, `CedarActionNames` and `CedarTypeNames`.

| ID | Cause |
|----|-------|
| `CEDAR001` | Cedar types, actions or policies are declared and there is no `[assembly: CedarNamespace(...)]` |
| `CEDAR002` | The attribute type has no Cedar mapping, or a record cycle |
| `CEDAR003` | An enum has no `[CedarEnum]` |
| `CEDAR004` | A property differs from the `From` model |
| `CEDAR005` | `MemberOf` is not a local entity or stub, or not a qualified name |
| `CEDAR006` | A Cedar type name, attribute name, action name, `[CedarActions]` type name, policy name or generated type constant name is declared twice |
| `CEDAR007` | A local class or struct without a `[CedarAttribute]` property is an attribute type |
| `CEDAR008` | An action is not a `const string` or enum member with a name, or its `Principal`, `Principals`, `Resource`, `Resources` or `Context` is not valid, or a singular and its plural are both set |
| `CEDAR009` | A policy member or typed expression is not supported. Use raw text |
| `CEDAR010` | A typed policy reads an attribute that the type does not export, or a context that the action scope does not provide |
| `CEDAR011` | A type in a typed policy scope or `Entity<T>` is not a local entity or stub |
| `CEDAR012` | The action of a typed policy is not a `[CedarAction]` field of a `[CedarActions]` type |
| `CEDAR013` | A generic base class has marked properties, a base does not resolve, or a marked property of a base class of another assembly is typed as a record, entity or stub of another assembly |
| `CEDAR014` | `CedarGeneratedNamespace` is not a valid C# namespace |

## Merge tool
`Oproto.Cedar.Merge` (library) and `Oproto.Cedar.Merge.Tool` (command `cedar-merge`) merge the files of several projects. Not published yet: run `dotnet Oproto.Cedar.Merge.Tool.dll`.
```bash
cedar-merge merge --input fragments --output-dir merged --put-schema-out merged/put-schema.json --cedar-validate
```
- A source is `<stem>.cedarschema.json` + `<stem>.cedarexternals.json` (+ `<stem>.cedarpolicies.json`) in one folder. The source name is the folder relative to the input folder (`fragments/billing/x` is `billing`), or the stem for files in the root. Names must be unique (exit 2).
- Options: `-i|--input`, `-c|--config`, `--exclude`, `--profile`, `--output-dir`, `--schema-out`, `--policies-out`, `--report-out`, `--put-schema-out`, `--max-schema-bytes`, `--max-namespaces`, `--max-policy-bytes`, `--max-templates`, `--max-policy-name-length`, `--schema-size-warning-percent`, `--cedar-validate`, `--cedar-path`. Defaults in the output folder: `merged.cedarschema.json`, `merged.cedarpolicies.json`, `merge-report.json`. The put-schema file has no default.
- Config keys (strict JSON): `profile`, `inputs`, `sources[{name,path}]`, `exclude`, `output{directory,schema,policies,report,putSchema}`, `limits{maxSchemaBytes,maxNamespaces,maxPolicyBytes,maxTemplates,maxPolicyNameLength,schemaSizeWarningPercent}`, `cedar{validate,path}`. A CLI value overrides it, and `--input` and `--exclude` replace the lists.
- Exit codes: 0 success, 1 merge errors (only the report is written), 2 usage or I/O error (nothing is written).
- Rules: an identical item of two sources collapses, a different one is `CEDARM010`. Every reference must resolve (`CEDARM022`). A stub needs an owner entity type (`CEDARM020`) and its attributes must match (`CEDARM021`). Policies merge by name (`CEDARM011`).
- Profile `verified-permissions`: schema 100000 compact bytes, 100 namespaces, 10000 bytes per policy, 40 templates (`CEDARM031` to `CEDARM034`), policy names of at most 145 characters from `[a-zA-Z0-9-/_]` (`CEDARM035`), empty namespace `CEDARM030`. The warning `CEDARM102` appears when the schema is at or above `schemaSizeWarningPercent` (default 80, whole number 0 to 100, 0 off, 100 never warns) of the limit and not above it. The check for an unconstrained template is not implemented. The Cedar CLI and Verified Permissions are left for it.
- Other codes: `CEDARM001` invalid JSON, `002`/`003` unpaired files, `004` bad `formatVersion`, `005` layout, `040` `cedar validate` failed, `101` assembly name differs (warning), `102` schema near the size limit (warning).
```csharp
using Oproto.Cedar.Merge;

var schema = """{ "Billing": { "entityTypes": { "Invoice": { } }, "actions": {} } }""";
var externals = """{ "formatVersion": 1, "assembly": "Billing", "namespace": "Billing", "externalTypes": [] }""";
MergeResult result = CedarMerger.Merge(new[] { new FragmentSource("billing", schema, externals) });
Console.WriteLine(result.Succeeded ? result.SchemaJson : string.Join("\n", result.Diagnostics.Select(d => d.Code)));
```
`FragmentFolder.Discover(root, exclude)` reads a folder. Output texts have no trailing newline. `MergeOptions.Profile` takes an `ITargetProfile` (`TargetProfiles.VerifiedPermissions(new ProfileLimits { ... })`). See `docs/merge/`.
## Validate the output
`cedar-merge merge --cedar-validate` runs `cedar validate` on the merged result. For one project alone, join the policy statements with `jq -r '[.policies[].statement] | join("\n\n")' x.cedarpolicies.json > policies.cedar` and run `cedar validate --schema x.cedarschema.json --schema-format json --policies policies.cedar`. A reference to a type that no fragment defines fails with `failed to resolve type` there, and with `CEDARM020` or `CEDARM022` in the merge. `tests/fixtures/cedar/validate.sh` merges the example with an owner fragment and validates it.
## Documentation snippets
A `csharp` fence that declares Cedar types needs its own `[assembly: CedarNamespace("...")]`, because the snippet assembly is separate from the fixture assembly. The snippet assembly is named `Billing`, so a snippet that uses the generated classes writes `using Billing.Cedar.Generated;`. A snippet that uses `Ulid` compiles against a stand-in struct from `tools/docs-validate/Fixtures/default/Ulid.cs`.
