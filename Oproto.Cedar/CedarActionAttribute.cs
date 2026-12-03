namespace Oproto.Cedar;

/// <summary>
/// Declares a field as a Cedar action. The field must be declared in a type that carries <see cref="CedarActionsAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class CedarActionAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the principal type of this action. It overrides the default of the container.
    /// </summary>
    public Type? Principal { get; set; }

    /// <summary>
    /// Gets or sets the resource type of this action. It overrides the default of the container.
    /// </summary>
    public Type? Resource { get; set; }

    /// <summary>
    /// Gets or sets the context type of this action. It overrides the default of the container.
    /// </summary>
    public Type? Context { get; set; }
}
