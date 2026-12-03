---
title: "Diagnostics"
category: "schema"
order: 14
keywords: ["diagnostics", "CEDAR001", "CEDAR002", "CEDAR003", "CEDAR004", "CEDAR005", "CEDAR006", "CEDAR007", "errors"]
---
[Documentation](../README.md) > [Cedar Schema](README.md) > Diagnostics
# Diagnostics
The source generator reports seven diagnostics. All of them are errors, and the generator emits no `CedarFragment` while one exists, so a broken fragment never looks usable. The help link of each diagnostic points to the heading with its ID on this page.

| ID | Title |
|----|-------|
| [CEDAR001](#cedar001) | Cedar namespace is missing |
| [CEDAR002](#cedar002) | Attribute type has no Cedar mapping |
| [CEDAR003](#cedar003) | Enum representation is missing |
| [CEDAR004](#cedar004) | Property does not match the linked model |
| [CEDAR005](#cedar005) | MemberOf is not a valid parent type |
| [CEDAR006](#cedar006) | Cedar name is declared more than once |
| [CEDAR007](#cedar007) | Attribute type has no Cedar properties |

In the documentation validator a generator error fails a snippet with the cause `generator`, reported on the first line of the block. Each example below that is meant to fail is a `csharp skip` fence marked with ❌.

## CEDAR001
**Cedar namespace is missing.** The project declares an entity, record or stub and has no `[assembly: CedarNamespace(...)]`. The generator reports it once, on the first Cedar type (ordered by file path, then position). `[assembly: CedarNamespace(null)]` and an argument that is not a string count as missing.

```csharp skip
// ❌ No namespace for the project
[CedarEntity]
public class Invoice { }
```

**Fix.** Declare the namespace once per project.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }
```

## CEDAR002
**Attribute type has no Cedar mapping.** The type of a `[CedarAttribute]` property is not in the [type mapping](type-mapping.md) and `Type` is not set. Reported on the property. The message says why:

- `ulong` can overflow `Long`, and `float` and `double` have no Cedar type.
- Dictionaries are not supported.
- A type is not in the table, such as `sbyte`, `object` or `TimeOnly`.
- A record contains itself, or `[CedarRecord]` types form a cycle. The Cedar CLI rejects such a cycle. Mapping that nests deeper than 32 levels, such as `class Tree : IEnumerable<Tree>`, is reported too.
- A Cedar type of another assembly is used as an attribute type. Cedar attributes of referenced assemblies are not read.
- A type implements `IEnumerable<T>` for more than one `T`.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    // ❌ CEDAR002: 'double' is not supported because Cedar has no floating point type
    [CedarAttribute] public double Total { get; set; }
}
```

**Fix.** Change the type, or name the Cedar type with `Type`.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute(Type = CedarType.Long)] public double Score { get; set; }
}
```

## CEDAR003
**Enum representation is missing.** An enum used as an attribute type, also as the element of a set, has no `[CedarEnum]`. Reported on the property.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

// ❌ CEDAR003: no [CedarEnum]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public InvoiceStatus Status { get; set; }
}
```

**Fix.** Declare the representation.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public InvoiceStatus Status { get; set; }
}
```

## CEDAR004
**Property does not match the linked model.** `From = typeof(Model)` is set, and a `[CedarAttribute]` property is missing on the model (the base types are searched) or has another type. The match is by C# property name. Reported on the property of the entity. The message says which of the two cases applies.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class InvoiceModel
{
    public string Number { get; set; } = "";
}

[CedarEntity(From = typeof(InvoiceModel))]
public class Invoice
{
    // ❌ CEDAR004: the model has no property with this name
    [CedarAttribute] public decimal Total { get; set; }
}
```

**Fix.** Add the property to the model, or remove it from the schema class.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class InvoiceModel
{
    public string Number { get; set; } = "";
    public decimal Total { get; set; }
}

[CedarEntity(From = typeof(InvoiceModel))]
public class Invoice
{
    [CedarAttribute] public decimal Total { get; set; }
}
```

## CEDAR005
**MemberOf is not a valid parent type.** `MemberOf` is neither a `typeof(...)` of a `[CedarEntity]` or `[CedarExternal]` type of this project nor a fully qualified name with at least two `::` separated identifiers. A `typeof(...)` of a type without a Cedar attribute, of a `[CedarRecord]`, or of another assembly is invalid. A number, an array or another constant is invalid. `MemberOf = null` counts as not set. Reported on the `[CedarEntity]` attribute.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

// ❌ CEDAR005: "Tenant" has no namespace segment
[CedarEntity(MemberOf = "Tenant")]
public class Invoice { }
```

**Fix.** Use a stub or a qualified name.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity(MemberOf = "Identity::Tenant")]
public class Invoice { }
```

## CEDAR006
**Cedar name is declared more than once.** Entities, records and stubs share one name space per project, and the names are fully qualified. The first declaration by file path and position is the original, and every later one is reported on its type identifier. The same check applies to the attributes of one type, by resolved name (`Name`, or the property name), reported on the property. Nested types use their simple name, so `A.Item` and `B.Item` collide.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

// ❌ CEDAR006: Cedar type name 'Billing::Invoice' is declared more than once
[CedarRecord]
public class Invoice { }
```

**Fix.** Rename one of the types. A stub that names a local entity collides in the same way, as do two stubs with one name.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

[CedarRecord]
public class InvoiceTotals { }
```
## CEDAR007
**Attribute type has no Cedar properties.** The type of a `[CedarAttribute]` property is a class or struct of this project that has no `[CedarAttribute]` property of its own, so it would map to an empty record. Reported on the property, also when the type is the element of a set or is nested in an inline record. Properties that a base class declares do not count. A type with `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]` is not reported, and neither is a property that sets `Type`.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class Money
{
    public decimal Amount { get; set; }
}

[CedarEntity]
public class Invoice
{
    // ❌ CEDAR007: 'Money' has no [CedarAttribute] property
    [CedarAttribute] public Money Total { get; set; } = new();
}
```

**Fix.** Mark the properties of the type, or set `Type` on the property.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class Money
{
    [CedarAttribute] public decimal Amount { get; set; }
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public Money Total { get; set; } = new();
}
```

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class Money
{
    public decimal Amount { get; set; }
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute(Type = CedarType.Decimal)] public Money Total { get; set; } = new();
}
```

An empty record that is meant to be empty takes `[CedarRecord]`.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarRecord]
public class Marker { }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public Marker Flag { get; set; } = new();
}
```
