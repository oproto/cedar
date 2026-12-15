---
title: "Actions"
category: "policies"
order: 21
keywords: ["actions", "CedarActions", "CedarAction", "appliesTo", "context", "CedarActionNames", "principal", "resource", "shared context", "base class", "token", "claims"]
---
[Documentation](../README.md) > [Actions and Policies](README.md) > Actions

# Actions

An action is a field that carries `[CedarAction]` inside a type that carries `[CedarActions]`. There are two styles, and a project can mix them. The generator writes each action into the `actions` object of the schema and emits a constant for it.

## Constants

The type is a class or struct. Each action is a `const string` field, and the value of the constant is the Cedar action name.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef { }

[CedarEntity]
public class Invoice
{
    [CedarAttribute] public string Number { get; set; } = "";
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
```

The schema gets two actions. Each one applies to `Identity::User` as principal and `Billing::Invoice` as resource, and `approveInvoice` has a context.

```json
{
  "Billing": {
    "actions": {
      "approveInvoice": {
        "appliesTo": {
          "principalTypes": ["Identity::User"],
          "resourceTypes": ["Billing::Invoice"],
          "context": { "type": "Billing::RequestContext" }
        }
      },
      "readInvoice": {
        "appliesTo": {
          "principalTypes": ["Identity::User"],
          "resourceTypes": ["Billing::Invoice"]
        }
      }
    }
  }
}
```

## Enum members

The type is an enum. The member name is the Cedar action name, and each member carries `[CedarAction]`.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef { }

[CedarEntity]
public class Invoice { }

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public enum InvoiceAdminAction
{
    [CedarAction] Void,
    [CedarAction] Archive,
}
```

This declares the actions `Void` and `Archive`. The enum has no `[CedarEnum]` attribute, because it is not an attribute type.

## Principal, resource and context

`[CedarActions]` sets the defaults for all its actions. `[CedarAction]` overrides a default for one action.

| Property | Type it names | Written as |
|----------|---------------|------------|
| `Principal` | A `[CedarEntity]` or `[CedarExternal]` type of this project | An entry of `principalTypes`: the qualified name of an entity, the declared name of a stub |
| `Resource` | The same kinds of type | An entry of `resourceTypes` |
| `Context` | A `[CedarRecord]` type of this project | `"context": {"type": "<namespace>::<Record>"}` |

- An action takes one principal type and one resource type. For several types of one side, see [Several principal and resource types](#several-principal-and-resource-types).
- A member value wins over the container default. `Principal = null` and a `typeof` that does not resolve count as not set, so the default applies.
- An action without a principal or a resource writes an empty array on that side, because the Cedar CLI rejects `appliesTo` without `principalTypes`. An action without a context has no `context` key.
- A type that is both an entity and a stub resolves as the entity.
- Any other type is `CEDAR008`: [Diagnostics](../schema/diagnostics.md#cedar008).

## Several principal and resource types

An action can apply to more than one principal type or resource type. `Principals` and `Resources` take an array of types, on `[CedarActions]` as the default of the container and on `[CedarAction]` for one action. They name the same kinds of type as `Principal` and `Resource`.

```csharp
using System.Collections.Generic;
using Oproto.Cedar;

[assembly: CedarNamespace("Shipping")]

[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
}

[CedarExternal("Identity::Group")]
public sealed class GroupRef { }

[CedarEnum(CedarEnumRepresentation.String)]
public enum ShipmentStatus { Open, Closed }

[CedarEntity]
public class Shipment
{
    [CedarAttribute] public ShipmentStatus Status { get; set; }
    [CedarAttribute] public long Weight { get; set; }
}

[CedarEntity]
public class Parcel
{
    [CedarAttribute] public ShipmentStatus Status { get; set; }
    [CedarAttribute] public string Label { get; set; } = "";
}

// view applies to two principal types and two resource types. The order of the arrays does not matter.
[CedarActions(
    Principals = new[] { typeof(UserRef), typeof(GroupRef) },
    Resources = new[] { typeof(Shipment), typeof(Parcel) })]
public static class ShipmentActions
{
    [CedarAction] public const string View = "view";

    // A value on the action replaces the default of the container for that side only.
    [CedarAction(Resource = typeof(Parcel))] public const string Label = "label";
}

public static class ShipmentPolicies
{
    // The scope names one resource type, so the condition reads an attribute of that type.
    [CedarPolicy]
    public static Policy ViewLabelledParcels => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(ShipmentActions.View),
            resource: r => r.Is<Parcel>())
        .When((p, r) => r.Label == "fragile");
}
```

The schema lists every type of each side, sorted ordinally:

```json
{
  "view": {
    "appliesTo": {
      "principalTypes": ["Identity::Group", "Identity::User"],
      "resourceTypes": ["Shipping::Parcel", "Shipping::Shipment"]
    }
  }
}
```

The rules:

- `Principal` and `Principals` cannot both be set on one attribute, and neither can `Resource` and `Resources`. The generator reports `CEDAR008` on the plural argument. Setting `Principal` on the container and `Principals` on one action is fine: the two attributes are separate.
- A value on the action, singular or plural, replaces the default of the container for that side. It does not add to it.
- `null`, an empty array and an array of only `null` declare nothing, so the default of the container applies.
- Every element is a `[CedarEntity]` or `[CedarExternal]` type of this project. An element that is not is `CEDAR008`, like a bad `Principal`.
- A type that is listed twice is written once. The output does not depend on the order of the array. An action with one type produces the same schema as before.

### Typed policies over several resource types

A typed policy takes the type of `r` from its resource scope (`r.Is<T>()`), so a condition reads the attributes of that one type. The compiler checks this: `r.Any()` gives `object`, and `r.Status` on it is a C# compile error (`CS1061`), not a `CEDAR` diagnostic. A typed policy therefore cannot read an attribute that exists on only some of the types of an action without narrowing the scope. Write one typed policy per type, as `ViewLabelledParcels` does, or write the policy as raw text.

Cedar checks a raw policy the same way. The Cedar CLI 4.15.0 validates every resource type that the action applies to. With the schema above (`Status` on both types, `Label` on `Parcel` only):

| Raw condition on `resource` (unconstrained) | `cedar validate` |
|---------------------------------------------|------------------|
| `resource.Status == "Open"` | Passes. Both types have `Status` with the same type. |
| `resource.Label == "x"` | Exit code 3: ``attribute `Label` on entity type `Shipping::Shipment` not found``. |
| `resource is Shipping::Parcel && resource.Label == "x"` | Passes. |

`tests/fixtures/cedar/multi-actions` and `validate.sh` check these results on every CI run. See [Cedar validation fixture](../../tests/fixtures/cedar/README.md).

## Sharing context fields
Cedar has no built-in context fields, and a schema cannot express inheritance. To share fields across actions, put them in a base class. The generator copies the `[CedarAttribute]` properties of the base classes into every `[CedarRecord]` that derives from it. The base class is a plain abstract class: it needs no Cedar attribute and adds no type to the schema.

```csharp
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
[CedarExternal("Identity::User")]
public sealed class UserRef { }
[CedarEntity]
public class Invoice { }
// The fields that every action of the project receives.
public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    [CedarAttribute] public bool MfaPresent { get; set; }
}
[CedarRecord]
public class ReadContext : CallerContext { }
[CedarRecord]
public class ApproveContext : CallerContext
{
    [CedarAttribute] public string? ApprovalTicket { get; set; }
}
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction(Context = typeof(ReadContext))] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(ApproveContext))] public const string Approve = "approveInvoice";
}
```

`ReadContext` has `MfaPresent` and `RequestId`. `ApproveContext` has `ApprovalTicket`, `MfaPresent` and `RequestId`. The schema writes the same text as if the properties were declared on each record. A typed policy reads an inherited attribute like any other, for example `c.MfaPresent` in `When<ReadContext>`. The rules for base classes are in [Declaring Entities](../schema/declaring-entities.md#base-classes).
### Sharing context fields from a contracts library
Several services can share one context base class when it lives in a library that they all reference. The library references `Oproto.Cedar`, declares the base class with `[CedarAttribute]` properties, and declares no Cedar type and no `[CedarNamespace]`: the base class adds nothing to a schema by itself. Each service derives its own `[CedarRecord]` contexts from it and declares its own namespace.
```csharp
using Oproto.Cedar;
namespace Contracts;
// The project of the contracts library. It has no Cedar type, so it needs no [CedarNamespace].
public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    [CedarAttribute] public bool MfaPresent { get; set; }
}
```
```csharp skip
// A service project that references the Contracts library. It is a separate assembly, so this block is not compiled here.
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
[CedarRecord]
public class ReadContext : Contracts.CallerContext { }
```
A typed policy reads `c.MfaPresent` in `When<ReadContext>` as for a base class of the project. The properties of a library base class must be scalars, collections of scalars or enums. A record, entity or stub type of the library is [CEDAR013](../schema/diagnostics.md#cedar013) for now. The details are in [Base classes from a library](../schema/declaring-entities.md#base-classes-from-a-library).
### Recipe: access token claims as shared context
With `IsAuthorizedWithToken`, Amazon Verified Permissions maps the claims of the access token to the context of the request, and the schema must declare them. A policy reads a claim as `context.token.<claim>`. See the [Verified Permissions documentation](https://docs.aws.amazon.com/verifiedpermissions/latest/apireference/API_CreateIdentitySource.html) for how an identity source maps tokens. Oproto.Cedar ships no claim types, because the claims depend on the identity provider. Declare the ones that your policies read:

```csharp
using System.Collections.Generic;
using Oproto.Cedar;
[assembly: CedarNamespace("Billing")]
[CedarExternal("Identity::User")]
public sealed class UserRef { }
[CedarEntity]
public class Invoice { }
// The claims that the policies read. A plain class that becomes an inline record.
// Name writes the claim name, because C# cannot use `client_id` or `custom:tenant` as a property name.
public class AccessTokenClaims
{
    [CedarAttribute(Name = "scope")] public HashSet<string> Scope { get; set; } = new();
    [CedarAttribute(Name = "client_id")] public string ClientId { get; set; } = "";
    // A claim that the token may not carry is optional.
    [CedarAttribute(Name = "custom:tenant")] public string? Tenant { get; set; }
}
// The shared base: every context that derives from it has the attribute `token`.
public abstract class TokenContext
{
    [CedarAttribute(Name = "token")] public AccessTokenClaims Token { get; set; } = new();
}
[CedarRecord]
public class ReadContext : TokenContext { }
[CedarRecord]
public class ApproveContext : TokenContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }
}
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction(Context = typeof(ReadContext))] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(ApproveContext))] public const string Approve = "approveInvoice";
}
public static class InvoicePolicies
{
    [CedarPolicy]
    public static Policy ReadNeedsScope => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When<ReadContext>((p, r, c) => c.Token.Scope.Contains("invoices/read"));
    [CedarPolicy]
    public static Policy ApproveNeedsTenantClient => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Approve),
            resource: r => r.Is<Invoice>())
        .When<ApproveContext>((p, r, c) =>
            c.MfaPresent
            && c.Token.ClientId == "billing-app"
            && Policy.Has(c.Token.Tenant)
            && c.Token.Tenant == "acme");
}
```

The context of both actions declares `token`, a record with the attributes `client_id` and `scope` (a `Set<String>`), and an optional `custom:tenant`. The manifest lists the policies by name, and the statements are:

```cedar
permit (
    principal is Identity::User,
    action == Billing::Action::"approveInvoice",
    resource is Billing::Invoice
)
when { context.MfaPresent && context.token.client_id == "billing-app" && context.token has "custom:tenant" && context.token["custom:tenant"] == "acme" };
permit (
    principal is Identity::User,
    action == Billing::Action::"readInvoice",
    resource is Billing::Invoice
)
when { context.token.scope.contains("invoices/read") };
```

- A claim name that is a plain identifier, such as `scope` or `client_id`, is written with a dot. A name with a colon or another character that is not an identifier character is written in bracket notation, `context.token["custom:tenant"]`, and tested with `context.token has "custom:tenant"`. This is the same rule as for any attribute ([Policies](policies.md#conditions)).
- The attribute names must be spelled as the claims are spelled in the token. The schema does not check them against the identity provider, and this recipe has not been run against Verified Permissions.
- An application can combine both bases in one chain, for example `TokenContext` over `CallerContext`, because the whole chain of base classes counts.
## Names and duplicates

- A constant must have a non-empty value. A value of only whitespace is a valid name, because Cedar allows any string.
- An action name is unique within a project (`CEDAR006`, "Action name"). Two `[CedarActions]` types with the same simple name are also `CEDAR006` ("Action container name"), because the constants nest under that name.
- A `[CedarActions]` type without a `[CedarAction]` member counts as a declaration. It needs `[assembly: CedarNamespace(...)]` and adds nothing to the schema.
- A `[CedarAction]` field in a type without `[CedarActions]` is ignored. A typed policy that names it gets `CEDAR012`.

## The generated constants

For each project with actions, the generator emits `CedarActionNames.g.cs`. It declares `CedarActionNames`, an `internal static class` in the namespace `<AssemblyName>.Cedar.Generated` (`Billing.Cedar.Generated` in these examples, see [Generated classes](../schema/README.md#generated-classes)), with one nested `internal static class` per `[CedarActions]` type and one `public const string` per action.

```csharp
using Oproto.Cedar;
using Billing.Cedar.Generated;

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

public static class AuditLog
{
    // "readInvoice", from the generated constant
    public static string ReadName => CedarActionNames.InvoiceActions.Read;
}
```

- Containers and members are sorted by name (ordinal). A name that is a C# keyword gets an `@` prefix.
- The constants exist for code that has to name an action, for example when it builds an authorization request. Typed policies of the same project reference the declared constant or enum member instead, because the generator cannot see generated code.
- The file is emitted only when the project has at least one action and no `CEDAR` error.

## Related

- A policy refers to an action through its field or enum member, see [Policies](policies.md). One policy can cover several actions with `a.In(...)`, see [Action sets](policies.md#action-sets). A policy that uses `action in Group` is written as raw Cedar text.
