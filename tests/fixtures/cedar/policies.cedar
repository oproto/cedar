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
