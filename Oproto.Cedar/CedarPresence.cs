namespace Oproto.Cedar;

/// <summary>
/// Whether a Cedar attribute is required, overriding the nullability of the property.
/// </summary>
public enum CedarPresence
{
    /// <summary>Presence follows the nullability of the property.</summary>
    Inferred = 0,

    /// <summary>The attribute is required.</summary>
    Required,

    /// <summary>The attribute is optional.</summary>
    Optional,
}
