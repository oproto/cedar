using System;
using System.Collections.Generic;
using Oproto.Cedar;

[assembly: CedarNamespace("Billing")]

namespace Oproto.Cedar.Examples;

// A stub for an entity type that another project owns. It declares a shape for reference only and
// adds no entity type to the Billing schema. The merge tool checks it against the owner's schema.
[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";
}

// Stubs for the principal and for a group of principals. The shape names only the attributes that this project reads.
[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
    [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
}

[CedarExternal("Identity::Group")]
public sealed class GroupRef { }

[CedarEntity(MemberOf = typeof(TenantRef))]
public class Invoice
{
    [CedarAttribute] public Guid Id { get; set; }
    [CedarAttribute] public decimal Total { get; set; }
    [CedarAttribute] public DateTimeOffset DueDate { get; set; }
    [CedarAttribute] public InvoiceStatus Status { get; set; }
    [CedarAttribute] public string? Notes { get; set; }
    [CedarAttribute] public string[] Tags { get; set; } = Array.Empty<string>();
    [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
    // Not marked, so it is not exported to the schema.
    public string CustomerTaxId { get; set; } = "";
}

[CedarEnum(CedarEnumRepresentation.String)]
public enum InvoiceStatus { Draft, Sent, Paid }

[CedarRecord]
public class BillingAddress
{
    [CedarAttribute] public string City { get; set; } = "";
    [CedarAttribute] public string Country { get; set; } = "";
}

// Context fields that every action of this project shares. A plain base class needs no Cedar attribute: the
// generator copies its marked properties into each context record that derives from it.
public abstract class CallerContext
{
    [CedarAttribute] public string RequestId { get; set; } = "";
    [CedarAttribute] public bool MfaPresent { get; set; }
}
// The context of an action: the attributes that the caller supplies with each request.
// ReadContext adds nothing to the shared fields. RequestContext adds one attribute of its own.
[CedarRecord]
public class ReadContext : CallerContext { }
[CedarRecord]
public class RequestContext : CallerContext
{
    [CedarAttribute] public string? ApprovalTicket { get; set; }
}

// Actions as constants: the value of the constant is the Cedar action name.
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public static class InvoiceActions
{
    [CedarAction(Context = typeof(ReadContext))] public const string Read = "readInvoice";
    [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
}

// Actions as enum members: the member name is the Cedar action name.
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
public enum InvoiceAdminAction
{
    [CedarAction] Void,
}

public static class InvoicePolicies
{
    // Raw Cedar text. The text is written to the manifest as it is, so any Cedar feature works.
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

    // A raw template: it has ?principal and ?resource slots, so the manifest marks it as a template.
    [CedarPolicy]
    public const string DelegatedRead = """
        permit (
            principal == ?principal,
            action == Billing::Action::"readInvoice",
            resource == ?resource
        );
        """;

    // A typed policy as a static property. Name pins the policy name that the manifest uses.
    [CedarPolicy(Name = "finance-can-read-invoices")]
    public static Policy FinanceCanReadInvoices => Policy.Permit(
            principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
            action: a => a.Equals(InvoiceActions.Read),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status != InvoiceStatus.Paid);

    // A typed policy as a static method. The action declares a context, so the condition may read it.
    [CedarPolicy]
    public static Policy ApproversNeedMfa() => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(InvoiceActions.Approve),
            resource: r => r.Is<Invoice>())
        .When<RequestContext>((p, r, c) => p.Roles.Contains("approver") && c.MfaPresent);

    // A typed forbid policy for an action that is declared as an enum member.
    [CedarPolicy]
    public static Policy NobodyVoidsPaidInvoices => Policy.Forbid(
            principal: p => p.Any(),
            action: a => a.Equals(InvoiceAdminAction.Void),
            resource: r => r.Is<Invoice>())
        .When((p, r) => r.Status == InvoiceStatus.Paid);
}
