namespace Oproto.Cedar;

/// <summary>
/// Declares a class or struct as a reusable Cedar record, emitted as a common type.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class CedarRecordAttribute : Attribute
{
}
