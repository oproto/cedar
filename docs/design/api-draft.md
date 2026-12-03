---
title: "API Draft"
category: "reference"
order: 81
keywords: ["design", "draft", "api", "attributes", "policy builder"]
---
[Documentation](../README.md) > [Design Decisions](README.md) > API Draft
# API Draft
A first sketch of how the decisions in [Design Decisions](README.md) could look in code. This is a draft for review. Every section now exists in code. The documented, compiled form is in [Cedar Schema](../schema/README.md) and [Actions and Policies](../policies/README.md). Where the two differ, the compiled documentation is right. The snippets below are abridged, so the documentation validator skips them.

## Namespace
```csharp skip
[assembly: CedarNamespace("Billing")]
```
## Entities
```csharp skip
[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice
{
    [CedarAttribute] public Ulid Id { get; set; }
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute] public DateTimeOffset DueDate { get; set; }
    [CedarAttribute] public InvoiceStatus Status { get; set; }
    [CedarAttribute] public string? Notes { get; set; }       // optional attribute
    public string CustomerTaxId { get; set; } = "";           // not marked, not exported
}

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }
```
## References to types defined elsewhere
```csharp skip
[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";   // optional shape this repository relies on
}
```
## Actions
Actions are declared in two styles, and the generator emits a constant for each action. An action is a field with `[CedarAction]` in a type with `[CedarActions]`. The first sketch put `Principal` and `Resource` on each action and used a `partial` class. The built form puts them on the container as defaults, and each action can override them. See [Actions](../policies/actions.md).
```csharp skip
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
}

[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public enum InvoiceAdminAction
{
    [CedarAction] Void,   // the member name is the action name
}
```
## Policies
`[CedarPolicy]` marks a policy. The policy name defaults to the member name. `Name = "..."` pins it, so renaming the member does not change the policy name. The attribute is accepted on a `const string` (raw text), on a static property that returns `Policy` and on a static method that returns `Policy` (typed form). The generator treats the property and the method the same way. See [Policies](../policies/policies.md).
### Raw text
```csharp skip
public static class InvoicePolicies
{
    [CedarPolicy]
    public const string FinanceCanReadInvoices = """
        permit (
            principal in Identity::Group::"finance",
            action == Billing::Action::"readInvoice",
            resource is Billing::Invoice
        );
        """;
}
```
A raw policy with `?principal` or `?resource` is a template. A separate attribute for templates was not needed.
### Typed form
The generator translates the expression to Cedar text at build time and checks it against the schema types. Allowed expressions are comparisons, `&&`, `||`, `!`, attribute access, set `Contains` and an optional-attribute `Has` check. Anything else is a build error that points to raw text. The `Policy` object is inert at runtime. The first sketch used `Policy.Permit(...)` with `p.In(Entity<GroupRef>("finance"))`. The built form writes `Policy.Entity<GroupRef>("finance")`, and `IsIn<UserRef, GroupRef>` for "a user in the group".
```csharp skip
public static class InvoicePolicies
{
    [CedarPolicy(Name = "finance-can-read-invoices")]
    public static Policy FinanceCanReadInvoices => Policy.Permit(
            principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status != InvoiceStatus.Paid);
}
```
`Policy.Entity<T>("id")` names one specific entity: the entity of type `T` with that ID. In the Cedar output it becomes the entity UID, for example `Identity::Group::"finance"`.
## Answers to the open questions of the first draft
1. A policy that references a type outside this project, when the stub declares no shape: the policy can name the type (`Is<T>`, `Entity<T>`), and it cannot read attributes of it (`CEDAR010`). A stub with a shape exposes the properties it declares.
2. Fragment file layout: one schema fragment, one externals file and one policy manifest per project (rows 2 and 44 under Proposed).
3. Policy templates use the same attribute. Raw text with `?principal` or `?resource` is a template (row 43).
