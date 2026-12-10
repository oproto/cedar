using System.Globalization;

namespace Oproto.Cedar.Merge.Tool.CommandLine;

/// <summary>What the command line asks for.</summary>
internal enum CommandKind
{
    Help,
    Version,
    Merge,
}

/// <summary>The parsed command line. A value that is null (or an empty list) was not given.</summary>
internal sealed class MergeArguments
{
    public CommandKind Command { get; private set; }

    public List<string> Inputs { get; } = new();

    public List<string> Excludes { get; } = new();

    public string? ConfigPath { get; private set; }

    public string? Profile { get; private set; }

    public string? OutputDirectory { get; private set; }

    public string? SchemaOut { get; private set; }

    public string? PoliciesOut { get; private set; }

    public string? ReportOut { get; private set; }

    public string? PutSchemaOut { get; private set; }

    public int? MaxSchemaBytes { get; private set; }

    public int? MaxNamespaces { get; private set; }

    public int? MaxPolicyBytes { get; private set; }

    public int? MaxTemplates { get; private set; }
    public int? MaxPolicyNameLength { get; private set; }
    public int? SchemaSizeWarningPercent { get; private set; }

    public bool CedarValidate { get; private set; }

    public string? CedarPath { get; private set; }

    /// <summary>Parses the arguments. Throws <see cref="ToolException"/> for a usage error.</summary>
    public static MergeArguments Parse(string[] args)
    {
        var result = new MergeArguments();
        if (args.Length == 0)
        {
            result.Command = CommandKind.Help;
            return result;
        }

        var first = args[0];
        if (first == "--help" || first == "-h")
        {
            result.Command = CommandKind.Help;
            return result;
        }

        if (first == "--version")
        {
            result.Command = CommandKind.Version;
            return result;
        }

        if (first != "merge")
        {
            throw new ToolException($"Unknown command '{first}'. The only command is 'merge'. Use 'cedar-merge --help' for usage.");
        }

        result.Command = CommandKind.Merge;
        for (var i = 1; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--help" || arg == "-h")
            {
                result.Command = CommandKind.Help;
                return result;
            }

            if (arg.Length < 2 || arg[0] != '-')
            {
                throw new ToolException($"Unexpected argument '{arg}'. Use 'cedar-merge merge --help' for usage.");
            }

            string name = arg;
            string? inline = null;
            var equals = arg.IndexOf('=');
            if (equals > 0)
            {
                name = arg.Substring(0, equals);
                inline = arg.Substring(equals + 1);
            }

            if (name == "--cedar-validate")
            {
                if (inline != null)
                {
                    throw new ToolException("The option '--cedar-validate' takes no value.");
                }

                result.CedarValidate = true;
                continue;
            }

            if (!IsValueOption(name))
            {
                throw new ToolException($"Unknown option '{name}'. Use 'cedar-merge merge --help' for usage.");
            }

            string value;
            if (inline != null)
            {
                value = inline;
            }
            else if (i + 1 < args.Length && !LooksLikeOption(args[i + 1]))
            {
                value = args[++i];
            }
            else
            {
                throw new ToolException($"The option '{name}' needs a value.");
            }

            if (value.Length == 0)
            {
                throw new ToolException($"The option '{name}' needs a value that is not empty.");
            }

            result.Apply(name, value);
        }

        return result;
    }

    private static bool LooksLikeOption(string text) => text.Length > 1 && text[0] == '-';

    private static bool IsValueOption(string name) => name switch
    {
        "-i" or "--input" or "-c" or "--config" or "--exclude" or "--profile" or "--output-dir"
            or "--schema-out" or "--policies-out" or "--report-out" or "--put-schema-out"
            or "--max-schema-bytes" or "--max-namespaces" or "--max-policy-bytes" or "--max-templates"
            or "--max-policy-name-length" or "--schema-size-warning-percent" or "--cedar-path" => true,
        _ => false,
    };

    private void Apply(string name, string value)
    {
        switch (name)
        {
            case "-i":
            case "--input":
                Inputs.Add(value);
                break;
            case "--exclude":
                Excludes.Add(value);
                break;
            case "-c":
            case "--config":
                ConfigPath = value;
                break;
            case "--profile":
                Profile = value;
                break;
            case "--output-dir":
                OutputDirectory = value;
                break;
            case "--schema-out":
                SchemaOut = value;
                break;
            case "--policies-out":
                PoliciesOut = value;
                break;
            case "--report-out":
                ReportOut = value;
                break;
            case "--put-schema-out":
                PutSchemaOut = value;
                break;
            case "--max-schema-bytes":
                MaxSchemaBytes = ParseCount(name, value);
                break;
            case "--max-namespaces":
                MaxNamespaces = ParseCount(name, value);
                break;
            case "--max-policy-bytes":
                MaxPolicyBytes = ParseCount(name, value);
                break;
            case "--max-templates":
                MaxTemplates = ParseCount(name, value);
                break;
            case "--max-policy-name-length":
                MaxPolicyNameLength = ParseCount(name, value);
                break;
            case "--schema-size-warning-percent":
                SchemaSizeWarningPercent = ParsePercent(name, value);
                break;
            case "--cedar-path":
                CedarPath = value;
                break;
        }
    }

    private static int ParsePercent(string name, string value)
    {
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number <= 100)
        {
            return number;
        }
        throw new ToolException($"The option '{name}' needs a whole number from 0 to 100, not '{value}'.");
    }
    private static int ParseCount(string name, string value)
    {
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        throw new ToolException($"The option '{name}' needs a whole number that is 0 or more, not '{value}'.");
    }
}
