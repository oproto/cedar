# Entity Patterns

This steering file describes the patterns that work with the Oproto.Cedar source generator, and the common mistakes. It covers the schema, actions and policies. See [cedar.md](cedar.md) for the API reference.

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

## Base classes

```csharp
// ✅ CORRECT: a plain abstract base shares marked properties. The generator copies them into each derived type.
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
}

[CedarRecord]
public class ReadContext : CallerContext { }

[CedarEntity]
public class Invoice : CallerContext
{
    [CedarAttribute] public string Number { get; set; } = "";
}
```

```csharp skip
// ❌ INCORRECT: a generic base class with marked properties (CEDAR013), and a hiding property with an inherited name (CEDAR006)
public abstract class Audited<T> { [CedarAttribute] public string RequestId { get; set; } = ""; }
[CedarEntity] public class Invoice : Audited<int> { }

public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
[CedarEntity] public class Receipt : Base { [CedarAttribute] public new string Name { get; set; } = ""; }
```

Interfaces and stubs are not flattened. A base class of a referenced assembly (a shared contracts library that references `Oproto.Cedar`) is flattened the same way. Its marked properties must be scalars, collections of scalars or enums. A marked property typed as a record, entity or stub of another assembly is `CEDAR013` on the derived type, because reading those types is deferred. A library that declares only base classes needs no `[CedarNamespace]`.

```csharp skip
// ✅ CORRECT: Contracts.CallerContext is declared in a referenced library with scalar [CedarAttribute] properties
[CedarRecord]
public class ReadContext : Contracts.CallerContext { }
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

A stub with properties is correct when it only states the shape that this project relies on. The merge tool checks it against the owner's definition (`CEDARM021`).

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

## Generated classes

```csharp
// ✅ CORRECT: the generated classes are in <AssemblyName>.Cedar.Generated (these examples are an assembly named Billing)
using Oproto.Cedar;
using Billing.Cedar.Generated;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

public static class TypeNames
{
    public const string InvoiceType = CedarTypeNames.Entities.Invoice;
}
```

```csharp skip
// ❌ INCORRECT: the generated classes are not in one namespace shared by all assemblies
using Oproto.Cedar.Generated;
```

Set the MSBuild property `CedarGeneratedNamespace` to use another namespace (a valid C# namespace, else `CEDAR014`). Two assemblies that both declare Cedar types can be used side by side with their own namespaces, for example in a test project with `InternalsVisibleTo`.

## Actions

```csharp
// ✅ CORRECT: a [CedarAction] constant or enum member in a [CedarActions] type
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef { }

[CedarEntity]
public class Invoice { }

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}
```

```csharp skip
// ❌ INCORRECT: a field that is not a const string, and a principal that is not an entity or a stub (CEDAR008)
[CedarActions(Principal = typeof(string))]
public static class InvoiceActions
{
    [CedarAction] public static readonly string Read = "readInvoice";
}
```

## Policies

```csharp
// ✅ CORRECT: raw text for a feature the typed form lacks (decimal), typed for the rest
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public bool Locked { get; set; }
}

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public const string BigInvoices = """
        permit (principal, action == Billing::Action::"readInvoice", resource is Billing::Invoice)
        when { resource.Total.greaterThan(decimal("100.0")) };
        """;

    [CedarPolicy]
    public static Policy OpenInvoices => Policy.Permit(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => !r.Locked);
}
```

```csharp skip
// ❌ INCORRECT: a string literal as the action (CEDAR012), a string method in a condition (CEDAR009)
[CedarPolicy]
public static Policy P => Policy.Permit(
        principal: p => p.Any(),
        action: a => a.Equals("readInvoice"),
        resource: r => r.Is<Invoice>())
    .When((p, r) => r.Number.StartsWith("INV"));
```

```csharp skip
// ❌ INCORRECT: a property that is not marked [CedarAttribute] (CEDAR010)
.When((p, r) => r.CustomerTaxId == "none")
```

## Quick reference

| Pattern | Correct | Incorrect |
|---------|---------|-----------|
| Namespace | `[assembly: CedarNamespace("Billing")]` | no attribute, or relying on the C# namespace |
| Generated classes | `using <AssemblyName>.Cedar.Generated;`, or the namespace set by `CedarGeneratedNamespace` | `using Oproto.Cedar.Generated;`, an invalid `CedarGeneratedNamespace` (`CEDAR014`) |
| Exported property | `[CedarAttribute]` | an unmarked property |
| Optional attribute | `string?`, `int?` or `Presence = CedarPresence.Optional` | a separate flag property |
| Enum | `[CedarEnum(CedarEnumRepresentation.String)]` | an unmarked enum |
| Parent type | `MemberOf = typeof(Stub)` or `"Ns::Type"` | `MemberOf = "Type"` |
| Type of another project | `[CedarExternal("Ns::Type")]` | copying its definition into this project |
| Floating point | `decimal`, or `Type = CedarType.Long` | `double`, `float` |
| Nested type | marked properties (declared or inherited), or `[CedarRecord]` | a class with no `[CedarAttribute]` property |
| Shared fields | a base class of this project or of a referenced library with scalar, collection or enum properties | a generic base with marked properties, a library base property typed as a record, entity or stub |
| Action | `[CedarAction] const string` or enum member in a `[CedarActions]` type | a `static readonly` field, a string literal in a policy |
| Action defaults | `[CedarActions(Principal = typeof(Stub), Resource = typeof(Entity))]` | a plain class as principal |
| Several types per action | `[CedarAction(Principals = new[] { typeof(A), typeof(B) })]`, a typed policy per resource type (`r.Is<T>()`) | `Principal` and `Principals` on one attribute (`CEDAR008`), `r.Any()` then an attribute |
| Policy name | the member name, or `[CedarPolicy(Name = "...")]` | two policies with one name |
| Typed policy | static property or method with an expression body that starts with `Policy.Permit` or `Policy.Forbid` | a block body, a helper call, an instance member |
| Policy outside the typed form | a `const string` with raw Cedar text | `decimal`, `like`, `action in Group` in a typed condition |
| Context in a condition | `.When<RequestContext>((p, r, c) => c.X)` with `a.Equals(<action with that Context>)`, or `a.In(...)` of actions that share that Context | `c.X` with `a.Any()` |

## Common mistakes
1. **No namespace**: a project with Cedar types needs `[assembly: CedarNamespace(...)]` (`CEDAR001`).
2. **Unmapped type**: `double`, `float`, `ulong`, dictionaries and `TimeOnly` are `CEDAR002`.
3. **Unmarked enum**: add `[CedarEnum]` (`CEDAR003`).
4. **Stale `From` model**: a marked property that the model lacks, or that has another type, is `CEDAR004`.
5. **Bad `MemberOf`**: use a stub of this project or a qualified name (`CEDAR005`).
6. **Duplicate names**: types and attributes need unique Cedar names (`CEDAR006`).
7. **Empty nested type**: a class or struct used as an attribute type needs a `[CedarAttribute]` property or `[CedarRecord]` (`CEDAR007`).
8. **Invalid action**: an action is a `const string` or an enum member with `[CedarAction]`, and its types are entities, stubs and `[CedarRecord]` types of the project (`CEDAR008`).
9. **Unsupported typed policy**: string methods, `decimal`, arithmetic, `?:`, variables and `action in Group` need raw text (`CEDAR009`). Several actions are `a.In(A, B)`.
10. **Unavailable attribute**: only `[CedarAttribute]` properties that the type declares or inherits from a base class (also of a referenced assembly), and `c.X` only for the named action's context (`CEDAR010`).
11. **Wrong scope type**: `Is<T>`, `IsIn`, `In`, `Equals` and `Entity<T>` take an entity or a stub of the project (`CEDAR011`).
12. **Undeclared action**: a policy names a `[CedarAction]` field, not a string literal (`CEDAR012`).
13. **Unreadable base class**: a generic base class with marked properties, a base that does not resolve, or a library base property typed as a record, entity or stub of another assembly (`CEDAR013`).
14. **Invalid generated namespace**: `CedarGeneratedNamespace` must be dot-separated identifiers, no keyword, no digit start, no empty segment (`CEDAR014`).
15. **Snippets in documentation**: a `csharp` fence that declares Cedar types carries its own `[assembly: CedarNamespace(...)]`.
