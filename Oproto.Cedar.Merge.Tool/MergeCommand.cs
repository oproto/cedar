using System.Globalization;
using System.Text;
using Oproto.Cedar.Merge.Tool.CommandLine;
using Oproto.Cedar.Merge.Tool.Configuration;

namespace Oproto.Cedar.Merge.Tool;

/// <summary>The <c>merge</c> command: settings, discovery, merge, Cedar validation and outputs.</summary>
internal static class MergeCommand
{
    private const string DefaultSchemaFile = "merged.cedarschema.json";
    private const string DefaultPoliciesFile = "merged.cedarpolicies.json";
    private const string DefaultReportFile = "merge-report.json";

    /// <summary>Runs the command. Throws <see cref="ToolException"/> for a usage or I/O error (exit 2).</summary>
    /// <returns>0 on success, 1 when the merge has errors.</returns>
    public static int Execute(MergeArguments args, TextWriter output, TextWriter error)
    {
        var config = args.ConfigPath == null ? null : MergeConfig.Load(args.ConfigPath);
        var settings = Settings.Create(args, config);

        var cedarBinary = settings.CedarValidate ? CedarCliValidator.Resolve(settings.CedarPath) : null;

        var sources = new List<FragmentSource>();
        var discoveryDiagnostics = new List<MergeDiagnostic>();
        Discover(settings, sources, discoveryDiagnostics);
        if (sources.Count == 0 && discoveryDiagnostics.Count == 0)
        {
            throw new ToolException("No sources found. A source is a <name>.cedarschema.json file with a <name>.cedarexternals.json file next to it.");
        }

        var duplicates = sources.GroupBy(s => s.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (duplicates.Count > 0)
        {
            throw new ToolException($"Source names must be unique. Duplicate: {string.Join(", ", duplicates.Select(d => "'" + d + "'"))}. Name them with 'sources' in a config file or use separate folders.");
        }

        var result = CedarMerger.Merge(sources, new MergeOptions { Profile = settings.Profile });
        if (discoveryDiagnostics.Count > 0)
        {
            result = result.WithDiagnostics(discoveryDiagnostics);
        }

        if (result.Succeeded && cedarBinary != null)
        {
            var findings = CedarCliValidator.Validate(cedarBinary, result.SchemaJson!, result.PolicyStatements()!);
            if (findings.Count > 0)
            {
                result = result.WithDiagnostics(findings);
            }
        }

        foreach (var diagnostic in result.Diagnostics)
        {
            error.WriteLine(Format(diagnostic));
        }

        var files = new List<KeyValuePair<string, string>>();
        if (settings.ReportOut != null)
        {
            files.Add(new KeyValuePair<string, string>(settings.ReportOut, result.Report.ToJson()));
        }

        if (!result.Succeeded)
        {
            OutputWriter.WriteAll(files);
            return 1;
        }

        if (settings.SchemaOut != null)
        {
            files.Add(new KeyValuePair<string, string>(settings.SchemaOut, result.SchemaJson!));
        }

        if (settings.PoliciesOut != null)
        {
            files.Add(new KeyValuePair<string, string>(settings.PoliciesOut, result.PolicyManifestJson!));
        }

        if (settings.PutSchemaOut != null)
        {
            files.Add(new KeyValuePair<string, string>(settings.PutSchemaOut, result.PutSchemaJson()!));
        }

        OutputWriter.WriteAll(files);
        var counts = result.Report.Counts;
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Merge succeeded: sources {counts.Sources}, namespaces {counts.Namespaces}, entity types {counts.EntityTypes}, common types {counts.CommonTypes}, actions {counts.Actions}, policies {counts.Policies}, warnings {counts.Warnings}."));
        return 0;
    }

    internal static string Format(MergeDiagnostic diagnostic)
    {
        var builder = new StringBuilder();
        builder.Append(diagnostic.Severity == MergeSeverity.Error ? "error " : "warning ")
            .Append(diagnostic.Code).Append(": ").Append(diagnostic.Message);
        if (diagnostic.Sources.Count > 0)
        {
            builder.Append(" [sources: ").Append(string.Join(", ", diagnostic.Sources)).Append(']');
        }

        if (diagnostic.Path != null)
        {
            builder.Append(" [path: ").Append(diagnostic.Path).Append(']');
        }

        return builder.ToString();
    }

    private static void Discover(Settings settings, List<FragmentSource> sources, List<MergeDiagnostic> diagnostics)
    {
        // A file that is reached twice is used once. Config sources come first, so they give the name.
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var configured in settings.ConfigSources)
        {
            var discovery = Run(configured.Path, settings.Exclude, configured.Name);
            if (discovery.Sources.Count > 1)
            {
                throw new ToolException($"The source folder '{configured.Path}' of '{configured.Name}' holds {discovery.Sources.Count} sources. A 'sources' entry must hold exactly one.");
            }

            if (discovery.Sources.Count == 0 && discovery.Diagnostics.Count == 0)
            {
                throw new ToolException($"No source found in the folder '{configured.Path}' of '{configured.Name}'.");
            }

            Add(configured.Path, discovery, seen, sources, diagnostics);
        }

        foreach (var input in settings.Inputs)
        {
            Add(Path.GetFullPath(input), Run(input, settings.Exclude, null), seen, sources, diagnostics);
        }
    }

    private static FragmentDiscovery Run(string folder, IReadOnlyList<string> exclude, string? name)
    {
        try
        {
            return FragmentFolder.Discover(folder, exclude, name);
        }
        catch (DirectoryNotFoundException e)
        {
            throw new ToolException($"The input folder '{folder}' does not exist.", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot read the input folder '{folder}': {e.Message}", e);
        }
    }

    private static void Add(string root, FragmentDiscovery discovery, HashSet<string> seen, List<FragmentSource> sources, List<MergeDiagnostic> diagnostics)
    {
        foreach (var source in discovery.Sources)
        {
            var key = Path.GetFullPath(Path.Combine(root, source.SchemaFile ?? source.Name));
            if (seen.Add(key))
            {
                sources.Add(source);
            }
        }

        diagnostics.AddRange(discovery.Diagnostics);
    }

    /// <summary>The effective settings: a CLI scalar overrides the config, a CLI list replaces the config list.</summary>
    private sealed class Settings
    {
        public List<string> Inputs { get; } = new();

        public List<ConfigSource> ConfigSources { get; } = new();

        public List<string> Exclude { get; } = new();

        public ITargetProfile Profile { get; private set; } = null!;

        public string? SchemaOut { get; private set; }

        public string? PoliciesOut { get; private set; }

        public string? ReportOut { get; private set; }

        public string? PutSchemaOut { get; private set; }

        public bool CedarValidate { get; private set; }

        public string? CedarPath { get; private set; }

        public static Settings Create(MergeArguments args, MergeConfig? config)
        {
            var settings = new Settings();

            if (args.Inputs.Count > 0)
            {
                settings.Inputs.AddRange(args.Inputs);
            }
            else if (config != null)
            {
                settings.Inputs.AddRange(config.Inputs);
            }

            if (config != null)
            {
                settings.ConfigSources.AddRange(config.Sources);
            }

            if (settings.Inputs.Count == 0 && settings.ConfigSources.Count == 0)
            {
                throw new ToolException("No input. Give --input <folder> or a config file with 'inputs' or 'sources'.");
            }

            settings.Exclude.AddRange(args.Excludes.Count > 0 ? args.Excludes : config?.Exclude ?? new List<string>());

            var limits = new ProfileLimits
            {
                MaxSchemaBytes = args.MaxSchemaBytes ?? config?.MaxSchemaBytes ?? ProfileLimits.Default.MaxSchemaBytes,
                MaxNamespaces = args.MaxNamespaces ?? config?.MaxNamespaces ?? ProfileLimits.Default.MaxNamespaces,
                MaxPolicyBytes = args.MaxPolicyBytes ?? config?.MaxPolicyBytes ?? ProfileLimits.Default.MaxPolicyBytes,
                MaxTemplates = args.MaxTemplates ?? config?.MaxTemplates ?? ProfileLimits.Default.MaxTemplates,
                MaxPolicyNameLength = args.MaxPolicyNameLength ?? config?.MaxPolicyNameLength ?? ProfileLimits.Default.MaxPolicyNameLength,
                SchemaSizeWarningPercent = args.SchemaSizeWarningPercent ?? config?.SchemaSizeWarningPercent ?? ProfileLimits.Default.SchemaSizeWarningPercent,
            };
            var profileName = args.Profile ?? config?.Profile ?? VerifiedPermissionsProfile.ProfileName;
            settings.Profile = TargetProfiles.Find(profileName, limits)
                ?? throw new ToolException($"Unknown profile '{profileName}'. Known profiles: {string.Join(", ", TargetProfiles.Names)}.");

            // Layers, strongest first: CLI path, CLI directory, config path, config directory.
            var cliDirectory = args.OutputDirectory == null ? null : Path.GetFullPath(args.OutputDirectory);
            settings.SchemaOut = Output(args.SchemaOut, cliDirectory, config?.SchemaOut, config?.OutputDirectory, DefaultSchemaFile);
            settings.PoliciesOut = Output(args.PoliciesOut, cliDirectory, config?.PoliciesOut, config?.OutputDirectory, DefaultPoliciesFile);
            settings.ReportOut = Output(args.ReportOut, cliDirectory, config?.ReportOut, config?.OutputDirectory, DefaultReportFile);
            settings.PutSchemaOut = args.PutSchemaOut != null ? Path.GetFullPath(args.PutSchemaOut) : config?.PutSchemaOut;

            var outputs = new[] { settings.SchemaOut, settings.PoliciesOut, settings.ReportOut, settings.PutSchemaOut }.Where(p => p != null).Select(p => p!).ToList();
            if (outputs.Count == 0)
            {
                throw new ToolException("No output configured. Give --output-dir, --schema-out, --policies-out, --report-out or --put-schema-out, or set 'output' in the config file.");
            }

            var clash = outputs.GroupBy(p => p, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
            if (clash != null)
            {
                throw new ToolException($"Two outputs write the same file '{clash.Key}'.");
            }

            settings.CedarValidate = args.CedarValidate || (config?.CedarValidate ?? false);
            settings.CedarPath = args.CedarPath ?? config?.CedarPath;
            return settings;
        }

        private static string? Output(string? cliPath, string? cliDirectory, string? configPath, string? configDirectory, string defaultName)
        {
            if (cliPath != null)
            {
                return Path.GetFullPath(cliPath);
            }

            if (cliDirectory != null)
            {
                return Path.Combine(cliDirectory, defaultName);
            }

            if (configPath != null)
            {
                return configPath;
            }

            return configDirectory == null ? null : Path.Combine(configDirectory, defaultName);
        }
    }
}
