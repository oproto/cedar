namespace Oproto.Cedar;

/// <summary>
/// A Cedar type that overrides the type inferred from a property.
/// </summary>
public enum CedarType
{
    /// <summary>The type is inferred from the property type.</summary>
    Inferred = 0,

    /// <summary>Cedar <c>String</c>.</summary>
    String,

    /// <summary>Cedar <c>Long</c>.</summary>
    Long,

    /// <summary>Cedar <c>Boolean</c>.</summary>
    Boolean,

    /// <summary>Cedar <c>decimal</c> extension type.</summary>
    Decimal,

    /// <summary>Cedar <c>datetime</c> extension type.</summary>
    Datetime,

    /// <summary>Cedar <c>duration</c> extension type.</summary>
    Duration,

    /// <summary>Cedar <c>ipaddr</c> extension type.</summary>
    IpAddr,
}
