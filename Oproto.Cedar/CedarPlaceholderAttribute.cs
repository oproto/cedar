namespace Oproto.Cedar;

/// <summary>
/// Gives the build, tests, documentation validation and packaging a type to exercise.
/// It is not part of the design of the library and will be replaced or removed once the design settles.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CedarPlaceholderAttribute : Attribute
{
}
