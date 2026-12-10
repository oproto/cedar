// Status exists on both resource types of the action "view", with one type, so an unconstrained resource may read it.
permit (
    principal,
    action == Shipping::Action::"view",
    resource
)
when {
    resource.Status == "Open"
};

// Label exists on Parcel only, so the policy narrows the resource first.
permit (
    principal,
    action == Shipping::Action::"view",
    resource
)
when {
    resource is Shipping::Parcel && resource.Label == "x"
};
