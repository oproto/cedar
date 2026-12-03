---
title: "Declaring Entities"
category: "schema"
order: 11
keywords: ["CedarNamespace", "CedarEntity", "CedarAttribute", "CedarEnum", "CedarRecord", "From", "opt-in"]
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
- Only properties declared on the class itself are exported. Inherited properties, static properties and indexers are not, even when marked.
- A nullable property (`int?`, `string?`) is optional (`"required": false`). `Presence = CedarPresence.Required` or `CedarPresence.Optional` overrides this.
- `Type` names the Cedar type for a property whose .NET type is not in the [type mapping](type-mapping.md).
- A positional record needs the target on the attribute: `public record Invoice([property: CedarAttribute] string Number);`.

Two attributes of one type with the same resolved name are [CEDAR006](diagnostics.md#cedar006).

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

## Related
- [Type Mapping](type-mapping.md)
- [External References](external-references.md), for `MemberOf`
- [Diagnostics](diagnostics.md)
