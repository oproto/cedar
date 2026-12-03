# Entity Patterns

This steering file describes the patterns that work with the Oproto.Cedar source generator, and the common mistakes. Only the schema side exists: actions and policies are not implemented. See [cedar.md](cedar.md) for the API reference.

## Namespace

```csharp
// ✅ CORRECT: one namespace attribute per project
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }
```

```csharp skip
// ❌ INCORRECT: Cedar types and no namespace (CEDAR001). There is no fallback to the C# namespace.
[CedarEntity]
public class Invoice { }
```

## Opt-in properties

```csharp
// ✅ CORRECT: mark each exported property
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    public string CustomerTaxId { get; set; } = "";   // stays out of the schema
}
```

```csharp skip
// ❌ INCORRECT: expecting every property to be exported. Only [CedarAttribute] properties are.
[CedarEntity]
public class Invoice
{
    public string Number { get; set; } = "";
}
```

## Types that Cedar cannot represent

```csharp skip
// ❌ INCORRECT: float, double and ulong have no Cedar mapping (CEDAR002)
[CedarAttribute] public double Total { get; set; }
```

```csharp
// ✅ CORRECT: use decimal, or name the Cedar type with Type
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute(Type = CedarType.Long)] public double Points { get; set; }
}
```

## Enums

```csharp
// ✅ CORRECT: every enum used as an attribute declares its representation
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

```csharp skip
// ❌ INCORRECT: an enum without [CedarEnum] (CEDAR003)
public enum InvoiceStatus { Draft, Sent, Paid }
```

## Parents and references to types of other projects

`MemberOf` is declared on the child. A parent type that another project defines is named by a stub or by a qualified string. The generator never defines it.

```csharp
// ✅ CORRECT: a stub, or a qualified string
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::Tenant")]
public sealed class TenantRef;

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice { }

[CedarEntity(MemberOf = "Identity::Group")]
public class Receipt { }
```

```csharp skip
// ❌ INCORRECT: a string without a namespace segment (CEDAR005)
[CedarEntity(MemberOf = "Tenant")]
public class Invoice { }
```

```csharp skip
// ❌ INCORRECT: a stub that is meant to define the type. A stub emits a reference only,
// so the type stays undefined in this fragment and `cedar validate` reports `failed to resolve type`
// until the owner's fragment is merged.
[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";
}
```

A stub with properties is correct when it only states the shape that this project relies on. The merge tool is meant to check it against the owner's definition.

## Records

```csharp
// ✅ CORRECT: [CedarRecord] for a shared common type, a plain class for an inline record
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarRecord]
public class BillingAddress
{
    [CedarAttribute] public string City { get; set; } = "";
}

public class Contact
{
    [CedarAttribute] public string Email { get; set; } = "";
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
    [CedarAttribute] public Contact Contact { get; set; } = new();
}
```

## Types without Cedar properties

```csharp
// ✅ CORRECT: mark the properties of a nested type, or use [CedarRecord] for an intentionally empty record
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class Money
{
    [CedarAttribute] public decimal Amount { get; set; }
}

[CedarRecord]
public class Marker { }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public Money Total { get; set; } = new();
    [CedarAttribute] public Marker Flag { get; set; } = new();
}
```

```csharp skip
// ❌ INCORRECT: a class of the project with no [CedarAttribute] property is an attribute type (CEDAR007)
public class Money
{
    public decimal Amount { get; set; }
}

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public Money Total { get; set; } = new();
}
```

## Names

```csharp skip
// ❌ INCORRECT: one Cedar name twice (CEDAR006). Entities, records and stubs share one name space.
[CedarEntity] public class Invoice { }
[CedarRecord] public class Invoice { }
```

## Quick reference

| Pattern | Correct | Incorrect |
|---------|---------|-----------|
| Namespace | `[assembly: CedarNamespace("Billing")]` | no attribute, or relying on the C# namespace |
| Exported property | `[CedarAttribute]` | an unmarked property |
| Optional attribute | `string?`, `int?` or `Presence = CedarPresence.Optional` | a separate flag property |
| Enum | `[CedarEnum(CedarEnumRepresentation.String)]` | an unmarked enum |
| Parent type | `MemberOf = typeof(Stub)` or `"Ns::Type"` | `MemberOf = "Type"` |
| Type of another project | `[CedarExternal("Ns::Type")]` | copying its definition into this project |
| Floating point | `decimal`, or `Type = CedarType.Long` | `double`, `float` |
| Nested type | marked properties, or `[CedarRecord]` | a class with no `[CedarAttribute]` property |

## Common mistakes
1. **No namespace**: a project with Cedar types needs `[assembly: CedarNamespace(...)]` (`CEDAR001`).
2. **Unmapped type**: `double`, `float`, `ulong`, dictionaries and `TimeOnly` are `CEDAR002`.
3. **Unmarked enum**: add `[CedarEnum]` (`CEDAR003`).
4. **Stale `From` model**: a marked property that the model lacks, or that has another type, is `CEDAR004`.
5. **Bad `MemberOf`**: use a stub of this project or a qualified name (`CEDAR005`).
6. **Duplicate names**: types and attributes need unique Cedar names (`CEDAR006`).
7. **Empty nested type**: a class or struct used as an attribute type needs a `[CedarAttribute]` property or `[CedarRecord]` (`CEDAR007`).
8. **Snippets in documentation**: a `csharp` fence that declares Cedar types carries its own `[assembly: CedarNamespace(...)]`.
