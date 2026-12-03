namespace Oproto.Cedar;

/// <summary>
/// Declares a Cedar policy. Put it on a <see langword="const"/> <see cref="string"/> field that holds the Cedar text, or on a
/// static property or method that returns a <see cref="Policy"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, Inherited = false)]
public sealed class CedarPolicyAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the policy name. When <see langword="null"/>, the member name is used.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets an optional description of the policy.
    /// </summary>
    public string? Description { get; set; }
}
