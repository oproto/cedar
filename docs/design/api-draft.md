---
title: "API Draft"
category: "reference"
order: 81
keywords: ["design", "draft", "api", "attributes", "policy builder"]
---
[Documentation](../README.md) > [Design Decisions](README.md) > API Draft
# API Draft
A first sketch of how the decisions in [Design Decisions](README.md) could look in code. This is a draft for review. The Namespace, Entities and References sections below now exist. Their documented, compiled form is in [Cedar Schema](../schema/README.md). Where the two differ, the compiled documentation is right. The Actions and Policies sections are not implemented, every name there is a placeholder, and every snippet is skipped by the documentation validator.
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
Actions can be declared in more than one style. This sketch shows one. Whatever the style, the generator emits a constant for each action.
```csharp skip
[CedarActions]
public static partial class InvoiceActions
{
    [CedarAction(Principal = typeof(UserRef), Resource = typeof(Invoice))]
    public const string Read = "readInvoice";
}
```
## Policies
`[CedarPolicy]` marks a policy. The policy name defaults to the member name. `Name = "..."` pins it, so renaming the member does not change the policy name. The attribute is accepted on a `const string` (raw text), on a static property that returns `Policy` and on a static method that returns `Policy` (typed form). The generator treats the property and the method the same way.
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
### Typed form
The generator translates the expression to Cedar text at build time and checks it against the schema types. Allowed expressions are comparisons, `&&`, `||`, `!`, attribute access, set `Contains` and an optional-attribute `Has` check. Anything else is a build error that points to raw text. The `Policy` object is inert at runtime.
```csharp skip
public static class InvoicePolicies
{
    [CedarPolicy(Name = "finance-can-read-invoices")]
    public static Policy FinanceCanReadInvoices => Policy
        .Permit(
            principal: p => p.In(Entity<GroupRef>("finance")),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status != InvoiceStatus.Paid);
}
```
`Entity<T>("id")` names one specific entity: the entity of type `T` with that ID. In the Cedar output it becomes the entity UID, for example `Identity::Group::"finance"`.
## Open questions for this draft
1. How the generator handles a policy that references a type outside this project, when the stub declares no shape.
2. Fragment file layout: one schema fragment and one policy manifest per project.
3. Whether policy templates use a separate attribute or the same one with placeholders.
