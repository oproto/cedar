using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Oproto.Cedar.SourceGenerator.Model;

/// <summary>
/// The C# namespace of the generated classes <c>CedarFragment</c>, <c>CedarActionNames</c> and <c>CedarTypeNames</c>.
/// It is <c>&lt;AssemblyName&gt;.Cedar.Generated</c> unless the MSBuild property <c>CedarGeneratedNamespace</c> sets another one.
/// Two assemblies then never declare the same generated type, so a project that sees the internals of both can use both.
/// </summary>
internal static class GeneratedNamespaceRules
{
    /// <summary>The MSBuild property that overrides the default. The package targets make it visible to the generator.</summary>
    public const string PropertyName = "CedarGeneratedNamespace";

    /// <summary>The key under which the generator reads <see cref="PropertyName"/> from the analyzer config options.</summary>
    public const string OptionKey = "build_property." + PropertyName;

    /// <summary>The suffix that follows the assembly name.</summary>
    public const string Suffix = "Cedar.Generated";

    /// <summary>The namespace of a compilation that has no assembly name (an assembly name is always set in a real build).</summary>
    public const string Fallback = "Cedar.Generated";

    /// <summary>The default namespace for an assembly name: <c>Billing.Api</c> is <c>Billing.Api.Cedar.Generated</c>.</summary>
    public static string Default(string? assemblyName)
    {
        var sanitized = SanitizeAssemblyName(assemblyName);
        return sanitized.Length == 0 ? Fallback : sanitized + "." + Suffix;
    }

    /// <summary>
    /// Turns an assembly name into a namespace. The name is split at each dot. In every segment a character that cannot be part of
    /// an identifier becomes <c>_</c>, an empty segment becomes <c>_</c>, and a segment that starts with a digit or is a C# keyword gets
    /// a leading <c>_</c>. An empty or whitespace name gives an empty string.
    /// </summary>
    public static string SanitizeAssemblyName(string? assemblyName)
    {
        if (assemblyName is null || assemblyName.Trim().Length == 0)
        {
            return string.Empty;
        }

        var result = new StringBuilder();
        var first = true;
        foreach (var segment in assemblyName.Split('.'))
        {
            if (!first)
            {
                result.Append('.');
            }

            first = false;
            result.Append(SanitizeSegment(segment));
        }

        return result.ToString();
    }

    /// <summary>
    /// True for a namespace that is written as dot-separated identifiers: no empty segment, no character that an identifier cannot
    /// contain, no digit at the start of a segment and no C# keyword as a segment. No escape (<c>@</c>) is accepted.
    /// </summary>
    public static bool IsValidNamespace(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        foreach (var segment in value.Split('.'))
        {
            if (!IsValidSegment(segment))
            {
                return false;
            }
        }

        return true;
    }

    private static string SanitizeSegment(string segment)
    {
        if (segment.Length == 0)
        {
            return "_";
        }

        var builder = new StringBuilder(segment.Length + 1);
        foreach (var character in segment)
        {
            builder.Append(SyntaxFacts.IsIdentifierPartCharacter(character) ? character : '_');
        }

        var text = builder.ToString();
        return SyntaxFacts.IsIdentifierStartCharacter(text[0]) && SyntaxFacts.GetKeywordKind(text) == SyntaxKind.None
            ? text
            : "_" + text;
    }

    private static bool IsValidSegment(string segment)
    {
        if (segment.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(segment[0]))
        {
            return false;
        }

        foreach (var character in segment)
        {
            if (!SyntaxFacts.IsIdentifierPartCharacter(character))
            {
                return false;
            }
        }

        return SyntaxFacts.GetKeywordKind(segment) == SyntaxKind.None;
    }
}
