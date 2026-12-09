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
    /// Gets or sets the principal types of this action, for an action that applies to several principal types. It replaces the
    /// default of the container, and is mutually exclusive with <see cref="Principal"/> on the same attribute. Duplicates are
    /// ignored, and an empty array or <see langword="null"/> declares nothing.
    /// </summary>
    public Type[]? Principals { get; set; }
    /// <summary>
    /// Gets or sets the resource types of this action, for an action that applies to several resource types. It replaces the
    /// default of the container, and is mutually exclusive with <see cref="Resource"/> on the same attribute. Duplicates are
    /// ignored, and an empty array or <see langword="null"/> declares nothing.
    /// </summary>
    public Type[]? Resources { get; set; }

    /// <summary>
    /// Gets or sets the context type of this action. It overrides the default of the container.
    /// </summary>
    public Type? Context { get; set; }
}
