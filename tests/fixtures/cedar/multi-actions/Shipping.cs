using Oproto.Cedar;

[assembly: CedarNamespace("Shipping")]

namespace Oproto.Cedar.Fixtures.MultiActions;

// Stubs for the principal types that the Identity project owns.
[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
    [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
}

[CedarExternal("Identity::Group")]
public sealed class GroupRef { }

[CedarEnum(CedarEnumRepresentation.String)]
public enum ShipmentStatus { Open, Closed }

// Two resource types of one action. Both have Status. Weight exists only on Shipment, Label only on Parcel.
[CedarEntity]
public class Shipment
{
    [CedarAttribute] public ShipmentStatus Status { get; set; }
    [CedarAttribute] public long Weight { get; set; }
}

[CedarEntity]
public class Parcel
{
    [CedarAttribute] public ShipmentStatus Status { get; set; }
    [CedarAttribute] public string Label { get; set; } = "";
}

// One action for two principal types and two resource types. The types are listed in an unsorted order on purpose:
// the schema lists them sorted.
[CedarActions(
    Principals = new[] { typeof(UserRef), typeof(GroupRef) },
    Resources = new[] { typeof(Shipment), typeof(Parcel) })]
public static class ShipmentActions
{
    [CedarAction] public const string View = "view";
}

// The context of the two actions below. Both declare it, so one policy over both can read it.
[CedarRecord]
public class RequestContext
{
    [CedarAttribute] public bool MfaPresent { get; set; }
}
// Two actions with the same context, in the constant style, and one action in the enum style.
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Shipment), Context = typeof(RequestContext))]
public static class ShipmentChanges
{
    [CedarAction] public const string Cancel = "cancel";
    [CedarAction] public const string Reroute = "reroute";
}
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Shipment))]
public enum ShipmentHold
{
    [CedarAction] Hold,
}
public static class ShipmentPolicies
{
    // The scope names one resource type, so the condition reads an attribute of that type.
    [CedarPolicy]
    public static Policy ViewOpenShipments => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(ShipmentActions.View),
            resource: r => r.Is<Shipment>())
        .When((p, r) => r.Status == ShipmentStatus.Open && r.Weight < 1000);

    [CedarPolicy]
    public static Policy ViewLabelledParcels => Policy.Permit(
            principal: p => p.Is<GroupRef>(),
            action: a => a.Equals(ShipmentActions.View),
            resource: r => r.Is<Parcel>())
        .When((p, r) => r.Label == "fragile");

    // An action set of two constants: one policy, and the context that both actions declare can be read.
    [CedarPolicy]
    public static Policy CancelOrReroute => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.In(ShipmentChanges.Cancel, ShipmentChanges.Reroute),
            resource: r => r.Is<Shipment>())
        .When<RequestContext>((p, r, c) => c.MfaPresent);

    // An action set that mixes a constant and an enum member. The two actions have different contexts, so the condition does not read one.
    [CedarPolicy]
    public static Policy CancelOrHold => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.In(ShipmentChanges.Cancel, ShipmentHold.Hold),
            resource: r => r.Is<Shipment>())
        .When((p, r) => r.Status == ShipmentStatus.Open);
}

public static class Program
{
    public static void Main()
    {
    }
}
