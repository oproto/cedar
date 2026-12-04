using System;
using Oproto.Cedar;
[assembly: CedarNamespace("Smoke")]
namespace Oproto.Cedar.AotSmoke;
// A stub for an entity type that another project owns. The merge checks it against the owner's definition.
[CedarExternal("Identity::Tenant")]
public sealed class TenantRef
{
    [CedarAttribute] public string Plan { get; set; } = "";
}
[CedarExternal("Identity::User")]
public sealed class UserRef
{
    [CedarAttribute] public string Department { get; set; } = "";
}
[CedarEnum(CedarEnumRepresentation.String)]
public enum DocumentState { Draft, Published }
[CedarRecord]
public class DocumentOwner
{
    [CedarAttribute] public string Name { get; set; } = "";
}
[CedarEntity(MemberOf = typeof(TenantRef))]
public class Document
{
    [CedarAttribute] public Guid Id { get; set; }
    [CedarAttribute] public DocumentState State { get; set; }
    [CedarAttribute] public string? Title { get; set; }
    [CedarAttribute] public string[] Labels { get; set; } = Array.Empty<string>();
    [CedarAttribute] public DocumentOwner Owner { get; set; } = new();
}
[CedarActions(Principal = typeof(UserRef), Resource = typeof(Document))]
public static class DocumentActions
{
    [CedarAction] public const string Read = "readDocument";
}
public static class DocumentPolicies
{
    [CedarPolicy(Name = "readers-read-published-documents")]
    public static Policy ReadersReadPublished => Policy.Permit(
            principal: p => p.Is<UserRef>(),
            action: a => a.Equals(DocumentActions.Read),
            resource: r => r.Is<Document>())
        .When((p, r) => r.State == DocumentState.Published);
}
