namespace Oproto.Cedar;

/// <summary>
/// Declares a stub for an entity type that another assembly or repository defines.
/// The stub describes the shape this code relies on and emits no schema type.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class CedarExternalAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CedarExternalAttribute"/> class.
    /// </summary>
    /// <param name="name">The fully qualified Cedar name, for example <c>Identity::Tenant</c>.</param>
    public CedarExternalAttribute(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Gets the fully qualified Cedar name of the external entity type.
    /// </summary>
    public string Name { get; }
}
