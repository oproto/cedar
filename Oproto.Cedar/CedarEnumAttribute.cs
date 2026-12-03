namespace Oproto.Cedar;

/// <summary>
/// Declares how an enum is represented in Cedar.
/// </summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class CedarEnumAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CedarEnumAttribute"/> class.
    /// </summary>
    /// <param name="representation">How enum values are represented in Cedar.</param>
    public CedarEnumAttribute(CedarEnumRepresentation representation)
    {
        Representation = representation;
    }

    /// <summary>
    /// Gets how enum values are represented in Cedar.
    /// </summary>
    public CedarEnumRepresentation Representation { get; }
}
