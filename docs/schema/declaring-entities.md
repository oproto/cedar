---
title: "Declaring Entities"
category: "schema"
order: 11
keywords: ["CedarTypeNames", "CedarNamespace", "CedarEntity", "CedarAttribute", "CedarEnum", "CedarRecord", "From", "opt-in", "base class", "inheritance"]
---
[Documentation](../README.md) > [Cedar Schema](README.md) > Declaring Entities
# Declaring Entities
All attributes are in the namespace `Oproto.Cedar`.

## Namespace
Each project declares its Cedar namespace once, with an assembly attribute. The generator does not fall back to the C# namespace or to an empty namespace. A project that declares Cedar types and no namespace gets [CEDAR001](diagnostics.md#cedar001).

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]
```

The namespace is the schema key and the prefix of every type name in policies, for example `Billing::Invoice`. Changing it later is a breaking change. Several projects can share one namespace or use one each. The library does not recommend either. Amazon Verified Permissions requires a non-empty key, and the generator passes `""` through unchanged when it is declared on purpose.

## Entities
`[CedarEntity]` on a class or struct declares a Cedar entity type. The Cedar name is the C# simple name, so `Invoice` in the namespace `Billing` is `Billing::Invoice`. Two types with the same simple name in one project collide ([CEDAR006](diagnostics.md#cedar006)), even when they are in different C# namespaces.

A class can be a domain model or a separate schema class. Records and structs work too.

## Attributes
Only properties marked with `[CedarAttribute]` are exported. A property without the attribute is not part of the schema.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    [CedarAttribute(Name = "due")] public DateTimeOffset DueDate { get; set; }
    [CedarAttribute] public string? Notes { get; set; }      // optional
    public string CustomerTaxId { get; set; } = "";          // not marked, not exported
}
```

- The Cedar attribute name is the C# property name, unchanged. `Name` sets another one.
- Only marked instance properties are exported: the ones the class declares and the ones it inherits from a base class of the project or of a referenced assembly (see [Base classes](#base-classes)). Static properties and indexers are not exported, even when marked.
- A nullable property (`int?`, `string?`) is optional (`"required": false`). `Presence = CedarPresence.Required` or `CedarPresence.Optional` overrides this.
- `Type` names the Cedar type for a property whose .NET type is not in the [type mapping](type-mapping.md).
- A positional record needs the target on the attribute: `public record Invoice([property: CedarAttribute] string Number);`.

Two attributes of one type with the same resolved name are [CEDAR006](diagnostics.md#cedar006).

## Base classes
Cedar has no inheritance, so the generator flattens: the marked properties of the base classes of a `[CedarEntity]` or `[CedarRecord]` type become attributes of its own shape. This lets several records or entities share fields, for example the context of every action.

```csharp
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
// A plain abstract class works as a shared base. It needs no Cedar attribute and emits no type.
public abstract class Audited
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    public string Note { get; set; } = "";                      // not marked, not exported
}
[CedarEntity]
public class Invoice : Audited
{
    [CedarAttribute] public string Number { get; set; } = "";   // Invoice has RequestId and Number
}
```

- The whole chain up to `object` counts, over any number of levels. A base that is a `[CedarRecord]` or `[CedarEntity]` still emits its own definition, and the derived type gets the attributes as well.
- The output is the same text as the same shape declared directly on the type. Attributes are sorted by name, so the order of the classes does not matter.
- An `override` counts once. Marking either the base property or the override is enough, and the closest marked member decides the name and options. A property that hides another with `new` is a second member, so it needs another name ([CEDAR006](diagnostics.md#cedar006)).
- A plain class that is used as an inline record flattens its base classes the same way, and a type whose only marked properties are inherited is not empty ([CEDAR007](diagnostics.md#cedar007) does not apply).
- Interfaces are not flattened. A stub (`[CedarExternal]`) is not flattened either: it declares its own shape.
- The base class can be declared in this project or in a referenced assembly (see [Base classes from a library](#base-classes-from-a-library)). A generic base class with marked properties is [CEDAR013](diagnostics.md#cedar013). A base class without marked properties is fine and silent.
- A marked property of a base class is checked against the `From` model like a declared one.
### Base classes from a library
A shared contracts library can define the base class, and every project that references it gets the properties. The library references `Oproto.Cedar` for the attributes. It declares no Cedar type and no `[CedarNamespace]`, because the base class emits nothing of its own: the properties are copied into the types that derive from it.
```csharp
using Oproto.Cedar;
namespace Contracts;
[CedarEnum(CedarEnumRepresentation.String)]
public enum Channel { Web, Api }
// A project that references this library can derive from CallerContext.
public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    [CedarAttribute(Name = "channel")] public Channel Via { get; set; }
    [CedarAttribute] public string? Region { get; set; }
}
```
```csharp skip
// A second project that references the Contracts library. It is a separate assembly, so this block is not compiled here.
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
[CedarRecord]
public class ReadContext : Contracts.CallerContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }   // ReadContext has MfaPresent, RequestId, Region and channel
}
```
The generator reads the properties from the metadata of the referenced assembly, with the same rules as for a base class of the project, including the `Name`, `Type` and `Presence` options, overrides and the order of the output. The output is the same text as the same shape declared directly in the consuming project.
- A property of a library base class can have a scalar type, a collection of scalars, a nullable form of these, or an enum. An enum needs `[CedarEnum]`, which is read from any assembly.
- A property whose type is a record, entity or stub of the library (or any class of another assembly that has marked properties) is [CEDAR013](diagnostics.md#cedar013) on the derived type. Reading those types from referenced assemblies is deferred. `Type = CedarType.String` or another explicit `Type` on the library property avoids the mapping, for a property that the library wants to export as a scalar.
- Only members that the compiler sees in the reference are read, so a marked property that is not `public` or `protected` in the library is not part of the shape.
- Optional means `?`. A library that is compiled without nullable reference types (`<Nullable>disable</Nullable>`) has no `string?`, so its `string` properties are required. Use `Presence = CedarPresence.Optional` in the library, or `int?`, which does not depend on that setting.
- Problems with a property of the library (an unmapped type, a name used twice) are reported on the derived type, because the property has no source position in the consuming project.
- A library that declares Cedar types of its own (`[CedarEntity]`, `[CedarRecord]`, `[CedarExternal]`, actions or policies) needs `[assembly: CedarNamespace(...)]` like any project, or its own build fails with [CEDAR001](diagnostics.md#cedar001). A library with only base classes needs none. The namespace of the library, if it has one, plays no role in the consuming project.
- The consuming project sees a changed library on the next build. The generator runs again when a reference changes.

## Enums
An enum must say how Cedar represents it. A missing choice is [CEDAR003](diagnostics.md#cedar003). `[CedarEnum]` is read from any assembly.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarEnum(CedarEnumRepresentation.Long)]
public enum Priority { Low = 1, High = 2 }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public InvoiceStatus Status { get; set; }   // String, "Draft", "Sent" or "Paid"
    [CedarAttribute] public Priority Priority { get; set; }      // Long, 1 or 2
}
```

The schema records only the Cedar type, `String` or `Long`. The allowed values are not part of it. Converting enum values to Cedar values at runtime is not implemented.

## Records
A class or struct used as an attribute type becomes a nested `Record`. Two forms exist.

- **Inline.** A plain class or struct of this project, with `[CedarAttribute]` properties, is written into the attribute. A class with no marked property is reported as [CEDAR007](diagnostics.md#cedar007). Mark `[CedarRecord]` on it when an empty record is intended.
- **Named.** `[CedarRecord]` emits one common type that every use refers to by name (`Billing::BillingAddress`).

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarRecord]
public class BillingAddress
{
    [CedarAttribute] public string City { get; set; } = "";
    [CedarAttribute] public string Country { get; set; } = "";
}

public class Contact
{
    [CedarAttribute] public string Email { get; set; } = "";
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public BillingAddress BillTo { get; set; } = new();   // common type reference
    [CedarAttribute] public Contact Contact { get; set; } = new();         // inline record
}
```

A record cannot contain itself, and a cycle between `[CedarRecord]` types is rejected ([CEDAR002](diagnostics.md#cedar002)), because the Cedar CLI rejects it as well.

## Entity-valued attributes
A property typed as a `[CedarEntity]` or `[CedarExternal]` class is an entity reference, not a nested record. See [External References](external-references.md).

## Checking against a model with `From`
A separate schema class can link to the domain model with `From`. The generator checks, at compile time, that every marked property exists on the model with the same type. The comparison uses the C# property name, looks through base types and ignores reference-type nullable annotations. `string` and `string?` match, `int` and `int?` do not. A difference is [CEDAR004](diagnostics.md#cedar004).

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class InvoiceModel
{
    public string Number { get; set; } = "";
    public decimal Total { get; set; }
    public string CustomerTaxId { get; set; } = "";
}

[CedarEntity(From = typeof(InvoiceModel))]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    [CedarAttribute] public decimal Total { get; set; }
}
```

If a type carries several Cedar attributes, it is resolved as an entity first, then as a stub, then as a record.

## Generated type names
The generator also emits `CedarTypeNames`, an `internal static class` in the namespace `<AssemblyName>.Cedar.Generated` (`Billing.Cedar.Generated` in these examples, see [Generated classes](README.md#generated-classes)), so that code can name a type without a string literal, for example when it builds an authorization request. It has one nested class for the entity types, one for the common types and one constant for the action type.
```csharp
using Oproto.Cedar;
using Billing.Cedar.Generated;
[assembly: CedarNamespace("Billing")]
[CedarExternal("Identity::User")]
public sealed class UserRef { }
[CedarEntity]
public class Invoice
{
    [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
}
[CedarRecord]
public class BillingAddress
{
    [CedarAttribute] public string City { get; set; } = "";
}
public static class CedarTypes
{
    public const string InvoiceType = CedarTypeNames.Entities.Invoice;               // "Billing::Invoice"
    public const string UserType = CedarTypeNames.Entities.Identity_User;            // "Identity::User"
    public const string AddressType = CedarTypeNames.CommonTypes.BillingAddress;     // "Billing::BillingAddress"
    public const string ActionType = CedarTypeNames.ActionType;                      // "Billing::Action"
}
```
- `Entities` has one constant for every `[CedarEntity]` and every `[CedarExternal]` stub. `CommonTypes` has one for every `[CedarRecord]`. `ActionType` is the qualified action type, the namespace followed by `::Action`, which is the prefix of an action UID such as `Billing::Action::"readInvoice"`.
- The member of a `[CedarEntity]` or `[CedarRecord]` is the C# simple name. The member of a stub is its declared name with `::` replaced by `_`, so `Identity::User` is `Identity_User`. A stub and a local type can therefore share a last segment.
- Members are sorted by name (ordinal). A name that is a C# keyword gets an `@` prefix.
- `Entities` is written only when the project has an entity or a stub, and `CommonTypes` only when it has a record. A stub whose name is not a qualified Cedar name has no constant. The file is emitted when the project has at least one entity, record or stub and no `CEDAR` error. A project with only actions or only policies does not get it.
- Two constants with one name in a nested class, or a constant named like its class (an entity named `Entities`, a record named `CommonTypes`), is [CEDAR006](diagnostics.md#cedar006) ("Entity type constant name" or "Common type constant name"). The nested classes are `Entities` and `CommonTypes`, so an entity named `CommonTypes` or a record named `Entities` is valid.
## Related
- [Type Mapping](type-mapping.md)
- [External References](external-references.md), for `MemberOf`
- [Diagnostics](diagnostics.md)
