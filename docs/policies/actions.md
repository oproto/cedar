---
title: "Actions"
category: "policies"
order: 21
keywords: ["actions", "CedarActions", "CedarAction", "appliesTo", "context", "CedarActionNames", "principal", "resource"]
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

- An action takes one principal type and one resource type.
- A member value wins over the container default. `Principal = null` and a `typeof` that does not resolve count as not set, so the default applies.
- An action without a principal or a resource writes an empty array on that side, because the Cedar CLI rejects `appliesTo` without `principalTypes`. An action without a context has no `context` key.
- A type that is both an entity and a stub resolves as the entity.
- Any other type is `CEDAR008`: [Diagnostics](../schema/diagnostics.md#cedar008).

## Names and duplicates

- A constant must have a non-empty value. A value of only whitespace is a valid name, because Cedar allows any string.
- An action name is unique within a project (`CEDAR006`, "Action name"). Two `[CedarActions]` types with the same simple name are also `CEDAR006` ("Action container name"), because the constants nest under that name.
- A `[CedarActions]` type without a `[CedarAction]` member counts as a declaration. It needs `[assembly: CedarNamespace(...)]` and adds nothing to the schema.
- A `[CedarAction]` field in a type without `[CedarActions]` is ignored. A typed policy that names it gets `CEDAR012`.

## The generated constants

For each project with actions, the generator emits `CedarActionNames.g.cs`. It declares `Oproto.Cedar.Generated.CedarActionNames`, an `internal static class` with one nested `internal static class` per `[CedarActions]` type and one `public const string` per action.

```csharp
using Oproto.Cedar;
using Oproto.Cedar.Generated;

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

- A policy refers to an action through its field or enum member, see [Policies](policies.md). A policy that uses `action in Group` is written as raw Cedar text.
