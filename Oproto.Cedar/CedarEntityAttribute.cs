namespace Oproto.Cedar;

/// <summary>
/// Declares a class or struct as a Cedar entity type.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class CedarEntityAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the parent entity type. Either a <see cref="Type"/> declared in the same
    /// assembly, or a fully qualified Cedar name such as <c>Identity::Tenant</c>.
    /// </summary>
    public object? MemberOf { get; set; }

    /// <summary>
    /// Gets or sets the model type that the attributes of this entity are checked against.
    /// </summary>
    public Type? From { get; set; }
}
