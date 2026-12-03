using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Oproto.Cedar.SourceGenerator.Model;

// Every type in this file is a value-equatable record. The pipeline models hold no ISymbol, SyntaxNode or
// Location, so an unchanged declaration compares equal after an edit elsewhere and the generator stays cached.

/// <summary>A source position that can be turned back into a <see cref="Location"/> when a diagnostic is reported.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan)
{
    public static LocationInfo? From(Location? location)
    {
        if (location is null || location.SourceTree is null)
        {
            return null;
        }

        return new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
    }

    public Location ToLocation() => Location.Create(FilePath, TextSpan, LineSpan);

    /// <summary>Orders by file path, then position. A missing location sorts last.</summary>
    public static int Compare(LocationInfo? left, LocationInfo? right)
    {
        if (left is null)
        {
            return right is null ? 0 : 1;
        }

        if (right is null)
        {
            return -1;
        }

        var byPath = string.CompareOrdinal(left.FilePath, right.FilePath);
        return byPath != 0 ? byPath : left.TextSpan.Start.CompareTo(right.TextSpan.Start);
    }
}

/// <summary>A diagnostic that is reported after the pipeline has combined its inputs.</summary>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> Arguments)
{
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params string[] arguments) =>
        new DiagnosticInfo(descriptor, location, new EquatableArray<string>(arguments));

    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(
            Descriptor,
            Location is null ? Microsoft.CodeAnalysis.Location.None : Location.ToLocation(),
            Arguments.Select(argument => (object)argument).ToArray());
}

/// <summary>A Cedar type expression, as it appears in an attribute, a set element or a common type.</summary>
internal abstract record CedarTypeExpr;

/// <summary>Cedar <c>String</c>, <c>Long</c> or <c>Boolean</c>.</summary>
internal sealed record PrimitiveTypeExpr(string Name) : CedarTypeExpr;

/// <summary>A Cedar extension type: <c>decimal</c>, <c>datetime</c>, <c>duration</c> or <c>ipaddr</c>.</summary>
internal sealed record ExtensionTypeExpr(string Name) : CedarTypeExpr;

internal sealed record SetTypeExpr(CedarTypeExpr Element) : CedarTypeExpr;

/// <summary>
/// An entity reference. A local name is the C# simple name of a type of this project and is qualified with the
/// Cedar namespace when written. A name that is not local is a stub's fully qualified name and is written as is.
/// </summary>
internal sealed record EntityRefExpr(string Name, bool IsLocal) : CedarTypeExpr;

/// <summary>A reference to a <c>[CedarRecord]</c> common type of this project, by its C# simple name.</summary>
internal sealed record CommonRefExpr(string Name) : CedarTypeExpr;

internal sealed record RecordTypeExpr(EquatableArray<AttributeModel> Attributes) : CedarTypeExpr;

internal sealed record AttributeModel(string Name, CedarTypeExpr Type, bool Required, LocationInfo? Location);

internal enum CedarTypeKind
{
    Entity,
    Record,
    External,
}

internal enum MemberOfKind
{
    /// <summary><c>MemberOf = typeof(X)</c>.</summary>
    Type,

    /// <summary><c>MemberOf = "Identity::Tenant"</c>.</summary>
    Text,

    /// <summary>Anything else, for example a number or an array.</summary>
    Invalid,
}

/// <summary>The <c>MemberOf</c> value of a <c>[CedarEntity]</c>. <c>Key</c> is the type key for a type and the text for a string.</summary>
internal sealed record MemberOfInfo(MemberOfKind Kind, string Key, string Display, LocationInfo? Location);

/// <summary>
/// An entity, a record or an external stub declared in the project.
/// <c>Name</c> is the C# simple name for an entity or record and the declared fully qualified Cedar name for a stub.
/// <c>TypeKey</c> is the fully qualified C# name that <c>typeof(...)</c> references are matched against.
/// </summary>
internal sealed record CedarTypeModel(
    CedarTypeKind Kind,
    string TypeKey,
    string Name,
    LocationInfo? Location,
    MemberOfInfo? MemberOf,
    EquatableArray<AttributeModel> Attributes,
    EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>The value of the assembly's <c>CedarNamespace</c> attribute. <c>Name</c> is null when it is missing.</summary>
internal sealed record NamespaceInfo(string? Name);

/// <summary>
/// What the generator produces. <c>SchemaJson</c> is null when nothing is emitted: no Cedar type is declared, or an error was found.
/// </summary>
internal sealed record FragmentResult(
    EquatableArray<DiagnosticInfo> Diagnostics,
    string? Namespace,
    string? SchemaJson,
    string? ExternalsJson)
{
    public static readonly FragmentResult Empty = new FragmentResult(default, null, null, null);
}
