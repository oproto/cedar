permit (
    principal is Identity::User,
    action == Billing::Action::"readInvoice",
    resource is Billing::Invoice
)
when {
    resource.Nope == 1
};
