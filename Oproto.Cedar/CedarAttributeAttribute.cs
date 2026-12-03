namespace Oproto.Cedar;

/// <summary>
/// Includes a property as an attribute of its Cedar entity, record or external stub.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CedarAttributeAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the Cedar attribute name. When <see langword="null"/>, the property name is used.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the Cedar type override. <see cref="CedarType.Inferred"/> maps from the property type.
    /// </summary>
    public CedarType Type { get; set; }

    /// <summary>
    /// Gets or sets whether the attribute is required. <see cref="CedarPresence.Inferred"/> follows nullability.
    /// </summary>
    public CedarPresence Presence { get; set; }
}
