using System.Globalization;
using System.Text;
namespace Oproto.Cedar.Merge;

/// <summary>
/// The rules of Amazon Verified Permissions: no empty namespace, the size and count limits of
/// <see cref="ProfileLimits"/>, and the policy name pattern <c>[a-zA-Z0-9-/_]*</c> with a length limit. A template whose principal or resource is unconstrained is not checked, because that
/// needs a Cedar parser. The Cedar CLI and Verified Permissions check it.
/// </summary>
public sealed class VerifiedPermissionsProfile : ITargetProfile
{
    /// <summary>The name of this profile.</summary>
    public const string ProfileName = "verified-permissions";

    private readonly ProfileLimits _limits;

    /// <summary>Creates the profile.</summary>
    /// <param name="limits">The limits, or null for <see cref="ProfileLimits.Default"/>.</param>
    public VerifiedPermissionsProfile(ProfileLimits? limits = null)
    {
        _limits = limits ?? ProfileLimits.Default;
    }

    /// <inheritdoc />
    public string Name => ProfileName;

    /// <inheritdoc />
    public IReadOnlyList<MergeDiagnostic> Check(ProfileInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var diagnostics = new List<MergeDiagnostic>();

        foreach (var ns in input.Namespaces)
        {
            if (ns.Name.Length == 0)
            {
                diagnostics.Add(Error(
                    MergeCodes.EmptyNamespace,
                    "The merged schema has a namespace with an empty name. Verified Permissions does not accept it.",
                    ns.Sources,
                    "/"));
            }
        }

        foreach (var item in input.SourceNamespaces)
        {
            if (item.Namespace.Length == 0)
            {
                diagnostics.Add(Error(
                    MergeCodes.EmptyNamespace,
                    $"The {item.File} file of source '{item.Source}' has an empty namespace. Verified Permissions does not accept it.",
                    new[] { item.Source },
                    "/namespace"));
            }
        }

        var allSources = input.Namespaces
            .SelectMany(ns => ns.Sources)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        if (input.CompactSchemaByteCount > _limits.MaxSchemaBytes)
        {
            diagnostics.Add(Error(
                MergeCodes.SchemaTooLarge,
                $"The merged schema is {input.CompactSchemaByteCount} bytes without whitespace, above the limit of {_limits.MaxSchemaBytes} bytes.",
                allSources,
                null));
        }
        else if (_limits.SchemaSizeWarningPercent > 0
            && _limits.SchemaSizeWarningPercent < 100
            && (long)input.CompactSchemaByteCount * 100 >= (long)_limits.MaxSchemaBytes * _limits.SchemaSizeWarningPercent)
        {
            var size = input.CompactSchemaByteCount;
            var max = _limits.MaxSchemaBytes;
            var percent = _limits.SchemaSizeWarningPercent;
            var tenths = max == 0 ? 0 : (long)size * 1000 / max;
            var threshold = ((long)max * percent + 99) / 100;
            diagnostics.Add(new MergeDiagnostic(
                MergeCodes.SchemaSizeWarning,
                MergeSeverity.Warning,
                $"The merged schema is {size} bytes without whitespace, {(tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture)}% of the limit of {max} bytes. The warning starts at {percent}% ({threshold} bytes).",
                allSources,
                null));
        }

        if (input.Namespaces.Count > _limits.MaxNamespaces)
        {
            diagnostics.Add(Error(
                MergeCodes.TooManyNamespaces,
                $"The merged schema has {input.Namespaces.Count} namespaces, above the limit of {_limits.MaxNamespaces}.",
                allSources,
                null));
        }

        foreach (var policy in input.Policies)
        {
            var nameProblem = DescribeNameProblem(policy.Name);
            if (nameProblem != null)
            {
                diagnostics.Add(Error(
                    MergeCodes.InvalidPolicyName,
                    $"The name of {policy.Kind} policy '{policy.Name}' is not accepted by Verified Permissions: {nameProblem}.",
                    policy.Sources,
                    "/policies/" + Escape(policy.Name)));
            }
            if (policy.StatementByteCount > _limits.MaxPolicyBytes)
            {
                diagnostics.Add(Error(
                    MergeCodes.PolicyTooLarge,
                    $"The statement of policy '{policy.Name}' is {policy.StatementByteCount} bytes, above the limit of {_limits.MaxPolicyBytes} bytes.",
                    policy.Sources,
                    "/policies/" + Escape(policy.Name)));
            }
        }

        var templates = input.Policies.Where(p => p.Kind == "template").ToList();
        if (templates.Count > _limits.MaxTemplates)
        {
            var templateSources = templates
                .SelectMany(p => p.Sources)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();
            diagnostics.Add(Error(
                MergeCodes.TooManyTemplates,
                $"There are {templates.Count} policy templates, above the limit of {_limits.MaxTemplates}.",
                templateSources,
                "/policies"));
        }

        return diagnostics;
    }

    private string? DescribeNameProblem(string name)
    {
        var problems = new List<string>();
        if (name.Length > _limits.MaxPolicyNameLength)
        {
            problems.Add($"it has {name.Length} characters, above the limit of {_limits.MaxPolicyNameLength}");
        }
        var offending = new List<string>();
        foreach (var rune in name.EnumerateRunes())
        {
            if (!IsAllowed(rune))
            {
                var text = $"'{rune}' (U+{rune.Value:X4})";
                if (!offending.Contains(text))
                {
                    offending.Add(text);
                }
            }
        }
        if (offending.Count > 0)
        {
            problems.Add($"it has the characters {string.Join(", ", offending)}, and only a-z, A-Z, 0-9, '-', '/' and '_' are allowed");
        }
        return problems.Count == 0 ? null : string.Join("; ", problems);
    }
    private static bool IsAllowed(Rune rune) =>
        rune.Value is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '/' or '_';
    private static string Escape(string segment) => segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static MergeDiagnostic Error(string code, string message, IReadOnlyList<string> sources, string? path) =>
        new MergeDiagnostic(code, MergeSeverity.Error, message, sources, path);
}
