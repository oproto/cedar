namespace Oproto.Cedar.Merge;

/// <summary>
/// The rules of Amazon Verified Permissions: no empty namespace, and the size and count limits of
/// <see cref="ProfileLimits"/>. A template whose principal or resource is unconstrained is not checked, because that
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

    private static string Escape(string segment) => segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static MergeDiagnostic Error(string code, string message, IReadOnlyList<string> sources, string? path) =>
        new MergeDiagnostic(code, MergeSeverity.Error, message, sources, path);
}
