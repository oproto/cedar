using System;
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
