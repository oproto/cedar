---
title: "Diagnostics"
category: "schema"
order: 14
keywords: ["diagnostics", "CEDAR001", "CEDAR002", "CEDAR003", "CEDAR004", "CEDAR005", "CEDAR006", "CEDAR007", "CEDAR008", "CEDAR009", "CEDAR010", "CEDAR011", "CEDAR012", "CEDAR013", "CEDAR014", "CedarGeneratedNamespace", "errors"]
---
[Documentation](../README.md) > [Cedar Schema](README.md) > Diagnostics
# Diagnostics
The source generator reports fourteen diagnostics. All of them are errors, and the generator emits no `CedarFragment` while one exists, so a broken fragment never looks usable. The help link of each diagnostic points to the heading with its ID on this page.

| ID | Title |
|----|-------|
| [CEDAR001](#cedar001) | Cedar namespace is missing |
| [CEDAR002](#cedar002) | Attribute type has no Cedar mapping |
| [CEDAR003](#cedar003) | Enum representation is missing |
| [CEDAR004](#cedar004) | Property does not match the linked model |
| [CEDAR005](#cedar005) | MemberOf is not a valid parent type |
| [CEDAR006](#cedar006) | Cedar name is declared more than once |
| [CEDAR007](#cedar007) | Attribute type has no Cedar properties |
| [CEDAR008](#cedar008) | Action declaration is not valid |
| [CEDAR009](#cedar009) | Policy declaration or expression is not supported |
| [CEDAR010](#cedar010) | Policy attribute is not available |
| [CEDAR011](#cedar011) | Policy type is not a Cedar entity or stub |
| [CEDAR012](#cedar012) | Action is not declared |
| [CEDAR013](#cedar013) | Base class cannot be read |
| [CEDAR014](#cedar014) | Generated namespace is not valid |

In the documentation validator a generator error fails a snippet with the cause `generator`, reported on the first line of the block. Each example below that is meant to fail is a `csharp skip` fence marked with ❌.

## CEDAR001
**Cedar namespace is missing.** The project declares an entity, record, stub, action type (`[CedarActions]`) or policy (`[CedarPolicy]`) and has no `[assembly: CedarNamespace(...)]`. The generator reports it once, on the first of these declarations (ordered by file path, then position). `[assembly: CedarNamespace(null)]` and an argument that is not a string count as missing.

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
**Cedar name is declared more than once.** Entities, records and stubs share one name space per project, and the names are fully qualified. Action names, the types that carry `[CedarActions]`, policy names and the constants of the generated `CedarTypeNames` are more name spaces, and the message names the kind: "Action name", "Action container name", "Policy name", "Entity type constant name" and "Common type constant name". The constant of a stub is its name with `::` replaced by `_`, so `A::B_C` and `A_B::C` collide, and so do a stub `Identity::User` and a local entity `Identity_User`. A constant cannot have the name of its nested class: an entity or stub named `Entities` and a record named `CommonTypes` are reported with "(a constant cannot have the name of its class)". A policy may have the name of a type or an action. Policy names are compared with ordinal comparison, so `Read` and `read` are different. The first declaration by file path and position is the original, and every later one is reported on its type identifier. The same check applies to the attributes of one type, by resolved name (`Name`, or the property name), reported on the property. The attributes that the type inherits from its base classes count too: a property of the derived type that has the name of a base class attribute is reported, with the base class in the message. This happens for a property that hides another with `new`, and for a `Name` that repeats an inherited name. Nested types use their simple name, so `A.Item` and `B.Item` collide.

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
**Attribute type has no Cedar properties.** The type of a `[CedarAttribute]` property is a class or struct of this project that has no `[CedarAttribute]` property of its own, so it would map to an empty record. Reported on the property, also when the type is the element of a set or is nested in an inline record. Marked properties that a base class declares count, so a type whose only marked properties are inherited is not reported. A type with `[CedarRecord]`, `[CedarEntity]` or `[CedarExternal]` is not reported, and neither is a property that sets `Type`.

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

## CEDAR008
**Action declaration is not valid.** The message starts with the action name (`Action 'readInvoice': ...`) and says what is wrong:

- A `[CedarAction]` field of a `[CedarActions]` type is not a `const string` (or an enum member), or its value is empty. Reported on the field.
- `Principal`, `Principals`, `Resource` or `Resources` names a type that is not a `[CedarEntity]` or `[CedarExternal]` type of this project, or an element of the array is not. Reported on the argument. A type of another assembly counts as not of this project.
- `Principal` and `Principals` (or `Resource` and `Resources`) are both set on one attribute: "Principal and Principals cannot both be set. Use Principals for several types." Reported on the plural argument.
- `Context` names a type that is not a `[CedarRecord]` of this project. Reported on the argument.

A bad default of `[CedarActions]` is reported once for the container, with the container name in the message, and not once per action.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public class Money
{
    [CedarAttribute] public decimal Amount { get; set; }
}

[CedarEntity]
public class Invoice { }

// ❌ CEDAR008: 'Money' is not a [CedarEntity] or [CedarExternal] type of this project
[CedarActions(Principal = typeof(Money), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}
```

**Fix.** Name an entity or a stub as the principal. Use a `const string` with a value for every action.

```csharp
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

## CEDAR009
**Policy declaration or expression is not supported.** The message starts with the policy name (`Policy 'P': ...`) and ends with "Use raw Cedar text ([CedarPolicy] on a const string) for this policy.", except for an empty `Name`. It is reported for:

- A member that is not a policy: a `static readonly string`, an instance member, a getter with a block, a block-bodied method, a field of type `Policy`. A policy is a `const string` field, or a static property or method that returns `Policy`.
- Empty policy text, or an empty `Name`.
- An action set without an action: `a.In()`.
- A typed policy whose chain does not start with `Policy.Permit` or `Policy.Forbid`, a scope that is not one call on its own parameter, and any expression outside the [allowed set](../policies/policies.md#conditions): string methods, arithmetic, `decimal` and other extension values, `?:`, local variables, an enum without `[CedarEnum]`.

A typed policy reports its first problem only, on the offending expression.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
}

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy NumberedInvoices => Policy.Permit(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        // ❌ CEDAR009: the call 'r.Number.StartsWith("INV")' is not supported
        .When((p, r) => r.Number.StartsWith("INV"));
}
```

**Fix.** Write the policy as raw Cedar text.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public static class InvoicePolicies
{
    [CedarPolicy]
    public const string NumberedInvoices = """
        permit (
            principal,
            action == Billing::Action::"readInvoice",
            resource is Billing::Invoice
        )
        when { resource.Number like "INV*" };
        """;
}
```

## CEDAR010
**Policy attribute is not available.** A typed policy reads `p.X`, `r.X` or `c.X`, and the type does not export `X`. A type exports the marked properties that it declares and the ones that it inherits from its base classes, also base classes of referenced assemblies. The message names the attribute, the type and the reason:

- The property is not marked `[CedarAttribute]`.
- A stub does not declare the property. A stub is not flattened, so its base classes do not count.
- The type itself belongs to another assembly. The Cedar attributes of types of referenced assemblies are not read, except for the properties that a base class of another assembly gives to a type of this project.
- The property is marked in a base class of another assembly that the generator cannot read, for example a generic base class. [CEDAR013](#cedar013) is reported on the type as well.
- The property has no Cedar type. The error on its declaration (`CEDAR002`) comes first.
- `c.X` is read and the action scope is not `a.Equals(<an action with a Context>)` or `a.In(<actions with one shared Context>)`, or the type argument of `When<TContext>` is not the context of that action. For `a.In(...)` with several actions, every action must declare that context type. The message names the actions and says to write the policy as raw text.

Reported on the member access that failed.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    public string CustomerTaxId { get; set; } = "";
}

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy TaxIdKnown => Policy.Permit(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        // ❌ CEDAR010: attribute 'CustomerTaxId' is not available on 'Invoice': not marked [CedarAttribute]
        .When((p, r) => r.CustomerTaxId == "none");
}
```

**Fix.** Mark the property with `[CedarAttribute]`, so the schema has it too.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
    [CedarAttribute] public string CustomerTaxId { get; set; } = "";
}

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy TaxIdKnown => Policy.Permit(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.CustomerTaxId == "none");
}
```

## CEDAR011
**Policy type is not a Cedar entity or stub.** The type argument of `Entity<T>`, `Is<T>`, `IsIn<T, TParent>`, `In` or `Equals<T>` in a typed policy is not a `[CedarEntity]` or `[CedarExternal]` type of this project. Reported on the type argument.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

public class Plain { }

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy AnyRead => Policy.Permit(
        principal: p => p.Any(),
        action: a => a.Equals(InvoiceActions.Read),
        // ❌ CEDAR011: 'Plain' is not a [CedarEntity] or [CedarExternal] type of this project
        resource: r => r.Is<Plain>());
}
```

**Fix.** Use an entity or a stub of the project.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy AnyRead => Policy.Permit(
        principal: p => p.Any(),
        action: a => a.Equals(InvoiceActions.Read),
        resource: r => r.Is<Invoice>());
}
```

## CEDAR012
**Action is not declared.** The action scope of a typed policy is not a field marked `[CedarAction]` of a type marked `[CedarActions]` (or an enum member of such a type). A string literal, a field of an ordinary class, a `[CedarAction]` field outside a `[CedarActions]` type and a constant of another assembly are not actions. In `a.In(...)` every argument is checked, and an array argument is not an action either. Reported on the argument.

```csharp skip
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy AnyRead => Policy.Permit(
        principal: p => p.Any(),
        // ❌ CEDAR012: '"readInvoice"' is not an action
        action: a => a.Equals("readInvoice"),
        resource: r => r.Is<Invoice>());
}
```

**Fix.** Reference the declared constant.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarEntity]
public class Invoice { }

[CedarActions(Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
}

public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy AnyRead => Policy.Permit(
        principal: p => p.Any(),
        action: a => a.Equals(InvoiceActions.Read),
        resource: r => r.Is<Invoice>());
}
```
## CEDAR013
**Base class cannot be read.** A `[CedarEntity]` or `[CedarRecord]` type, or a plain class used as an inline record, includes the `[CedarAttribute]` properties of its base classes, also those of base classes of referenced assemblies. The generator cannot do that in three cases, and it reports the derived type instead of writing an incomplete shape:
- A generic base class that has marked properties, because the type arguments would have to be substituted.
- A base class that does not resolve, for example because a library that it derives from is not referenced. The compiler reports it as well.
- A marked property of a base class of another assembly whose type is a record, entity or stub of another assembly, or another class of another assembly that has marked properties. Reading record, entity and stub types from referenced assemblies is deferred. Scalars, collections of scalars and enums are read.
A base class without marked properties is fine and silent, whatever its assembly. A stub (`[CedarExternal]`) is not flattened, so it never gets this error. Reported on the identifier of the derived type.
```csharp skip
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
public abstract class Audited<T>
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    public T? Payload { get; set; }
}
// ❌ CEDAR013: 'Invoice' derives from 'Audited<int>', a generic base class with [CedarAttribute] properties
[CedarEntity]
public class Invoice : Audited<int> { }
```
**Fix.** Declare the shared properties in a base class that is not generic. For a property of a library whose type is a record, entity or stub of the library, give it an explicit `Type` in the library when a scalar is what Cedar should see, or declare that property in a base class of this project. Reference every library that a base class derives from.
```csharp
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
public abstract class Audited
{
    [CedarAttribute] public string RequestId { get; set; } = "";
}
[CedarEntity]
public class Invoice : Audited { }
```

## CEDAR014

**Generated namespace is not valid.** The MSBuild property `CedarGeneratedNamespace` sets the C# namespace of the generated classes `CedarFragment`, `CedarActionNames` and `CedarTypeNames`, and its value is not a valid namespace. A valid value is dot-separated identifiers: no empty segment (`a..b`), no character that an identifier cannot contain (`My-App`, `a b`), no segment that starts with a digit (`1abc`), no C# keyword as a segment (`a.class`) and no `@` escape. The diagnostic has no source location. It is reported only when the project declares Cedar types, actions or policies, and the generator emits nothing while it exists.

```xml
<!-- ❌ CEDAR014: a hyphen cannot be part of a namespace -->
<PropertyGroup>
  <CedarGeneratedNamespace>My-App.Generated</CedarGeneratedNamespace>
</PropertyGroup>
```

**Fix.** Write a valid namespace, or remove the property to use the default, `<AssemblyName>.Cedar.Generated`. See [Generated classes](README.md#generated-classes).

```xml
<PropertyGroup>
  <CedarGeneratedNamespace>MyApp.Generated</CedarGeneratedNamespace>
</PropertyGroup>
```
