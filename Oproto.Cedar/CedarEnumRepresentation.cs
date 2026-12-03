namespace Oproto.Cedar;

/// <summary>
/// How an enum is represented in Cedar.
/// </summary>
public enum CedarEnumRepresentation
{
    /// <summary>The enum is a Cedar <c>String</c> holding the member name.</summary>
    String,

    /// <summary>The enum is a Cedar <c>Long</c> holding the numeric value.</summary>
    Long,
}
