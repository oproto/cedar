namespace Oproto.Cedar;

/// <summary>
/// Marks a class, struct or enum as a container of Cedar actions. Every field of the container that carries
/// <see cref="CedarActionAttribute"/> is an action of the Cedar namespace of the project.
/// </summary>
/// <remarks>
/// In a class or struct an action is a <see langword="const"/> <see cref="string"/> field, and the value of the constant is
/// the Cedar action name. In an enum an action is a member, and the member name is the Cedar action name.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, Inherited = false)]
public sealed class CedarActionsAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the default principal type of the actions of this container: a <see cref="CedarEntityAttribute"/> or
    /// <see cref="CedarExternalAttribute"/> type of the same assembly.
    /// </summary>
    public Type? Principal { get; set; }

    /// <summary>
    /// Gets or sets the default resource type of the actions of this container: a <see cref="CedarEntityAttribute"/> or
    /// <see cref="CedarExternalAttribute"/> type of the same assembly.
    /// </summary>
    public Type? Resource { get; set; }
    /// <summary>
    /// Gets or sets the default principal types of the actions of this container, for actions that apply to several principal
    /// types: <see cref="CedarEntityAttribute"/> or <see cref="CedarExternalAttribute"/> types of the same assembly. It is
    /// mutually exclusive with <see cref="Principal"/> on the same attribute. Duplicates are ignored, and an empty array or
    /// <see langword="null"/> declares nothing.
    /// </summary>
    public Type[]? Principals { get; set; }
    /// <summary>
    /// Gets or sets the default resource types of the actions of this container, for actions that apply to several resource
    /// types: <see cref="CedarEntityAttribute"/> or <see cref="CedarExternalAttribute"/> types of the same assembly. It is
    /// mutually exclusive with <see cref="Resource"/> on the same attribute. Duplicates are ignored, and an empty array or
    /// <see langword="null"/> declares nothing.
    /// </summary>
    public Type[]? Resources { get; set; }

    /// <summary>
    /// Gets or sets the default context type of the actions of this container: a <see cref="CedarRecordAttribute"/> type
    /// of the same assembly.
    /// </summary>
    public Type? Context { get; set; }
}
