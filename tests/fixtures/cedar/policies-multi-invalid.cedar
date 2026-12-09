permit (
    principal,
    action == Shipping::Action::"view",
    resource
)
when {
    resource.Label == "x"
};
