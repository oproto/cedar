namespace Oproto.Cedar;

/// <summary>
/// Sets the Cedar namespace that the schema fragment of this assembly is emitted under.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class CedarNamespaceAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CedarNamespaceAttribute"/> class.
    /// </summary>
    /// <param name="name">The Cedar namespace, for example <c>Billing</c>.</param>
    public CedarNamespaceAttribute(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Gets the Cedar namespace.
    /// </summary>
    public string Name { get; }
}
