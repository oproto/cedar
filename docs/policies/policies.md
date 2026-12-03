---
title: "Policies"
category: "policies"
order: 22
keywords: ["policies", "CedarPolicy", "Policy.Permit", "Policy.Forbid", "When", "Unless", "template", "raw text", "typed policy", "Entity", "Has", "Contains"]
---
[Documentation](../README.md) > [Actions and Policies](README.md) > Policies

# Policies

A policy is a member that carries `[CedarPolicy]`. It is either raw Cedar text or a typed expression that the generator translates to Cedar text at build time. Both end up in the [policy manifest](README.md#the-policy-manifest).

| Form | Member | Use it for |
|------|--------|-----------|
| Raw text | A `const string` field | Anything Cedar can express. Templates. `decimal`, `action in`, `like`. |
| Typed | A `static` property or a `static` method that returns `Policy` | Policies that the compiler can check against your own entity types, attributes and actions. |

`[CedarPolicy]` has two optional properties:

- `Name` pins the policy name. Without it the name is the member name. A pinned name survives a rename of the member, so a deploy step can match a policy in the store to a policy in code.
- `Description` is copied to the manifest.

Policy names are unique within a project (`CEDAR006`, "Policy name"). They are compared with ordinal comparison, and they are a name space of their own: a policy may have the name of a type or an action. `Name = ""` is `CEDAR009`. `Name = null` falls back to the member name.

## Raw text

The constant holds the Cedar text. Use a C# raw string literal so the Cedar quotes need no escaping.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public static class InvoicePolicies
{
    [CedarPolicy(Description = "Tenant members read sent invoices.")]
    public const string TenantReadsSentInvoices = """
        permit (
            principal is Identity::User,
            action == Billing::Action::"readInvoice",
            resource is Billing::Invoice
        )
        when {
            resource.Status == "Sent" &&
            resource.Total.greaterThan(decimal("0.0")) &&
            resource in Identity::Tenant::"acme"
        };
        """;
}
```

The generator does not parse raw text. It checks only that the constant is not empty and not whitespace (`CEDAR009`). Line endings are normalized to `\n` and the text is otherwise unchanged, with leading and trailing whitespace kept. The Cedar CLI is the validator: see [Validating the output](../schema/README.md#validating-the-output).

### Templates

A raw policy whose text contains `?principal` or `?resource` is a template, and the manifest marks it with `"kind": "template"`.

```csharp
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

public static class InvoicePolicies
{
    [CedarPolicy]
    public const string DelegatedRead = """
        permit (
            principal == ?principal,
            action == Billing::Action::"readInvoice",
            resource == ?resource
        );
        """;
}
```

The search is a case-sensitive text search, so a `?principal` inside a comment or a string literal also makes the policy a template. Creating policies from a template at runtime is not part of this library.

## Typed form

`Policy.Permit` and `Policy.Forbid` take three lambdas: the principal scope, the action scope and the resource scope. `When` and `Unless` add conditions. Every call writes one `when { }` or `unless { }` clause, in call order. The `Policy` object does nothing at runtime: the generator reads the syntax and the compiler checks the types.

```csharp
using System.Collections.Generic;
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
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
    [CedarAttribute] public int Priority { get; set; }
    [CedarAttribute] public bool Locked { get; set; }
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

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public enum InvoiceAdminAction
{
    [CedarAction] Void,
}

public static class InvoicePolicies
{
    // A static property. Name pins the policy name.
    [CedarPolicy(Name = "finance-can-read-invoices")]
    public static Policy FinanceCanReadInvoices => Policy.Permit(
            principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status != InvoiceStatus.Paid);

    // A static method. The condition reads the context of the action that the scope names.
    [CedarPolicy]
    public static Policy ApproversNeedMfa() => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Approve),
            resource: r => r.Is<Invoice>())
        .When<RequestContext>((p, r, c) => p.Roles.Contains("approver") && c.MfaPresent);

    // Forbid, an enum action, and a condition on an optional attribute.
    [CedarPolicy]
    public static Policy NobodyVoidsHeldInvoices => Policy.Forbid(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceAdminAction.Void),
            resource: r => r.Is<Invoice>())
        .When((p, r) => Policy.Has(r.Notes) && r.Notes == "hold")
        .Unless((p, r) => r.Priority >= 5 || r.Locked);
}
```

The three policies become this Cedar text:

```cedar
permit (
    principal is Identity::User in Identity::Group::"finance",
    action == Billing::Action::"readInvoice",
    resource is Billing::Invoice
)
when { resource.Status != "Paid" };

permit (
    principal is Identity::User,
    action == Billing::Action::"approveInvoice",
    resource is Billing::Invoice
)
when { principal.Roles.contains("approver") && context.MfaPresent };

forbid (
    principal,
    action == Billing::Action::"Void",
    resource is Billing::Invoice
)
when { resource has Notes && resource.Notes == "hold" }
unless { resource.Priority >= 5 || resource.Locked };
```

The layout is fixed: `permit (` or `forbid (`, the three scope lines indented by four spaces, `)`, one `when` or `unless` line per call, then `;`. The text has no trailing newline.

### Member shapes

- A static property with an expression body (`=> ...`) or an initializer (`= ...`), or a static, non-generic, parameterless method with an expression body. The declared type is `Policy` or `Policy<,>`.
- The chain starts with `Policy.Permit(...)` or `Policy.Forbid(...)` and continues with direct `.When` and `.Unless` calls.
- A getter with a block, a block-bodied method, a field of type `Policy`, an instance member and a chain that starts with another call are `CEDAR009`.

### Scopes

The scope arguments can be positional or named. Each is a lambda that makes one call on its parameter.

| Scope | Call | Cedar |
|-------|------|-------|
| Principal or resource, any | `p => p.Any()` | `principal` |
| Of a type | `p => p.Is<UserRef>()` | `principal is Identity::User` |
| In an entity | `p => p.In(Policy.Entity<GroupRef>("finance"))` | `principal in Identity::Group::"finance"` |
| Of a type, in an entity | `p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance"))` | `principal is Identity::User in Identity::Group::"finance"` |
| Exactly one entity | `r => r.Equals(Policy.Entity<Invoice>("inv-1"))` | `resource == Billing::Invoice::"inv-1"` |
| Action, any | `a => a.Any()` | `action` |
| Action, one | `a => a.Equals(InvoiceActions.Read)` or `a => a.Equals(InvoiceAdminAction.Void)` | `action == Billing::Action::"readInvoice"` |

- The type argument of `Is`, `IsIn`, `In`, `Equals` and `Entity<T>` is a `[CedarEntity]` or `[CedarExternal]` type of this project (`CEDAR011`).
- The action is a field marked `[CedarAction]` in a type marked `[CedarActions]`, or an enum member of such a type. A string literal or any other value is `CEDAR012`.
- `Policy.Entity<T>("id")` needs a constant string. With `using static Oproto.Cedar.Policy;` it is written `Entity<GroupRef>("finance")`.
- The type arguments `TPrincipal` and `TResource` of the policy come from the scope lambdas, so `r.Status` in a condition is typed. `p.Any()` gives `object`, so a condition cannot read attributes of such a principal.

### Conditions

| Expression | Cedar | Rule |
|------------|-------|------|
| `r.Status`, `p.Roles`, `c.MfaPresent` | `resource.Status`, `principal.Roles`, `context.MfaPresent` | The path starts at a lambda parameter and follows properties marked `[CedarAttribute]` that are declared on the type itself. Inherited properties are not exported, so they are not available. |
| `p`, `r` | `principal`, `resource` | The parameter itself, as an operand of `==` or `!=` with an entity. |
| `"text"`, `5`, `true`, constants, enum members | `"text"`, `5`, `true`, `"Paid"` | Anything the compiler folds to a constant of type `string`, `char`, `bool` or an integer type up to `long`. |
| `==`, `!=` | `==`, `!=` | Two operands of one kind: `String`, `Boolean`, `Long` or entity. |
| `<`, `<=`, `>`, `>=` | `<`, `<=`, `>`, `>=` | Both sides are `Long`. |
| `&&`, `\|\|`, `!` | `&&`, `\|\|`, `!` | Boolean operands. |
| A bare boolean attribute | `resource.Locked` | |
| `p.Roles.Contains("approver")` | `principal.Roles.contains("approver")` | The receiver is a set attribute, and the argument has the kind of the elements. |
| `Policy.Has(r.Notes)` | `resource has Notes` | Optional attributes. Only the last attribute of the path is checked. |
| `Policy.Entity<T>("id")` | `Billing::Invoice::"id"` | An entity operand. |

Parentheses are added only where Cedar needs them. For example `a && (b && c)` is written `a && b && c`, and `!(a || b)` keeps its parentheses.

Enum values follow the `[CedarEnum]` representation of the enum: the member name as a Cedar string for `String` (`"Paid"`), the integer value for `Long`. An enum without `[CedarEnum]` is `CEDAR009`. A cast such as `(Level)1` is matched to the first member with that value.

An attribute name that is not a plain identifier, or that is a Cedar keyword such as `if`, `in` or `like`, is written as `resource["ship-to"]` and `resource has "ship-to"`.

### The context of an action

`c.Attr` is allowed when all three hold:

1. the action scope is `a.Equals(<an action>)`,
2. that action has a `Context` of its own or from its container, and
3. the condition is written `When<TContext>` or `Unless<TContext>` with exactly that type.

The type argument cannot be inferred from the lambda, so it is written out. A three-parameter condition that never reads `c` is fine. Otherwise the policy gets `CEDAR010` with the part that is missing in the message.

### What goes to raw text

Everything outside the two tables is `CEDAR009`, and the message ends with the hint to use raw Cedar text. That includes:

- `decimal`, `datetime`, `duration`, `ipaddr` and other extension values as operands. Cedar compares them with methods, which the typed form does not write.
- String methods, `like`, arithmetic, conditionals (`?:`), `is` patterns, `?.`, local variables, helper methods and lambdas inside a condition.
- `action in [...]` and `action in Group`.
- Members of a primitive, a set or an extension value, such as `r.Total.Length` or `r.Tags.Count`.

A policy that needs one of these is written as a `const string`. Raw and typed policies can sit in one class, and both go to the same manifest.

## Checks and limits

- An error in one typed policy gives one diagnostic, on the first problem, with the location of the offending expression. The other policies are still analyzed.
- A type of another assembly exposes no attributes. A stub exposes the properties that it declares with `[CedarAttribute]`, so a policy that reads an attribute of an external type needs a stub with that property.
- The generator checks the structure of a typed policy against the declarations of the project. It does not run the Cedar validator. [Validating the output](../schema/README.md#validating-the-output) shows how to do that against the merged schema.
