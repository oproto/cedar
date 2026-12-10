using System.Text.Json;

namespace Oproto.Cedar.Merge.Tool.Configuration;

/// <summary>A source folder of the config file.</summary>
/// <param name="Name">The source name.</param>
/// <param name="Path">The full path of the folder.</param>
internal sealed record ConfigSource(string Name, string Path);

/// <summary>
/// The settings of a config file. Paths are full paths: a relative path of the file is resolved against the
/// directory of the config file. A value that is null (or an empty list) was not in the file.
/// </summary>
internal sealed class MergeConfig
{
    private const int MaxDepth = 16;

    public string? Profile { get; private set; }

    public List<string> Inputs { get; } = new();

    public List<ConfigSource> Sources { get; } = new();

    public List<string> Exclude { get; } = new();

    public bool HasInputs { get; private set; }

    public bool HasExclude { get; private set; }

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

    /// <summary>The Cedar CLI path: a full path when the value has a directory part, else a bare file name to look up on PATH.</summary>
    public string? CedarPath { get; private set; }

    /// <summary>Reads a config file. Throws <see cref="ToolException"/> when it cannot be read or is not valid.</summary>
    public static MergeConfig Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        string text;
        try
        {
            text = File.ReadAllText(fullPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot read the config file '{path}': {e.Message}", e);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = MaxDepth,
            });
            try
            {
                RejectDuplicateMembers(document.RootElement);
            }
            catch (JsonException)
            {
                document.Dispose();
                throw;
            }
        }
        catch (JsonException e)
        {
            throw new ToolException($"The config file '{path}' is not valid JSON: {e.Message}", e);
        }

        using (document)
        {
            var reader = new Reader(path, Path.GetDirectoryName(fullPath)!);
            return reader.Read(document.RootElement);
        }
    }

    // JsonDocument rejects a duplicate member name only from .NET 9 (AllowDuplicateProperties), so the tool checks it
    // itself, the same way on every target framework.
    private static void RejectDuplicateMembers(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in element.EnumerateObject())
                {
                    if (!names.Add(property.Name))
                    {
                        throw new JsonException($"Duplicate member name '{property.Name}'.");
                    }

                    RejectDuplicateMembers(property.Value);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    RejectDuplicateMembers(item);
                }

                break;
        }
    }

    private sealed class Reader
    {
        private readonly string _display;
        private readonly string _directory;
        private readonly MergeConfig _config = new();

        public Reader(string display, string directory)
        {
            _display = display;
            _directory = directory;
        }

        public MergeConfig Read(JsonElement root)
        {
            foreach (var member in Members(root, string.Empty))
            {
                switch (member.Name)
                {
                    case "profile":
                        _config.Profile = String(member.Value, "profile");
                        break;
                    case "inputs":
                        _config.HasInputs = true;
                        foreach (var item in Array(member.Value, "inputs"))
                        {
                            _config.Inputs.Add(ResolvePath(String(item, "inputs[]")));
                        }

                        break;
                    case "sources":
                        ReadSources(member.Value);
                        break;
                    case "exclude":
                        _config.HasExclude = true;
                        foreach (var item in Array(member.Value, "exclude"))
                        {
                            _config.Exclude.Add(String(item, "exclude[]"));
                        }

                        break;
                    case "output":
                        ReadOutput(member.Value);
                        break;
                    case "limits":
                        ReadLimits(member.Value);
                        break;
                    case "cedar":
                        ReadCedar(member.Value);
                        break;
                    default:
                        throw Unknown(string.Empty, member.Name);
                }
            }

            return _config;
        }

        private void ReadSources(JsonElement value)
        {
            foreach (var item in Array(value, "sources"))
            {
                string? name = null;
                string? path = null;
                foreach (var member in Members(item, "sources[]"))
                {
                    switch (member.Name)
                    {
                        case "name":
                            name = String(member.Value, "sources[].name");
                            break;
                        case "path":
                            path = ResolvePath(String(member.Value, "sources[].path"));
                            break;
                        default:
                            throw Unknown("sources[]", member.Name);
                    }
                }

                if (name == null || path == null)
                {
                    throw new ToolException($"{Prefix()}an entry of 'sources' needs both 'name' and 'path'.");
                }

                _config.Sources.Add(new ConfigSource(name, path));
            }
        }

        private void ReadOutput(JsonElement value)
        {
            foreach (var member in Members(value, "output"))
            {
                var text = String(member.Value, "output." + member.Name);
                switch (member.Name)
                {
                    case "directory":
                        _config.OutputDirectory = ResolvePath(text);
                        break;
                    case "schema":
                        _config.SchemaOut = ResolvePath(text);
                        break;
                    case "policies":
                        _config.PoliciesOut = ResolvePath(text);
                        break;
                    case "report":
                        _config.ReportOut = ResolvePath(text);
                        break;
                    case "putSchema":
                        _config.PutSchemaOut = ResolvePath(text);
                        break;
                    default:
                        throw Unknown("output", member.Name);
                }
            }
        }

        private void ReadLimits(JsonElement value)
        {
            foreach (var member in Members(value, "limits"))
            {
                var number = member.Name == "schemaSizeWarningPercent"
                    ? Percent(member.Value, "limits." + member.Name)
                    : Count(member.Value, "limits." + member.Name);
                switch (member.Name)
                {
                    case "maxSchemaBytes":
                        _config.MaxSchemaBytes = number;
                        break;
                    case "maxNamespaces":
                        _config.MaxNamespaces = number;
                        break;
                    case "maxPolicyBytes":
                        _config.MaxPolicyBytes = number;
                        break;
                    case "maxTemplates":
                        _config.MaxTemplates = number;
                        break;
                    case "maxPolicyNameLength":
                        _config.MaxPolicyNameLength = number;
                        break;
                    case "schemaSizeWarningPercent":
                        _config.SchemaSizeWarningPercent = number;
                        break;
                    default:
                        throw Unknown("limits", member.Name);
                }
            }
        }

        private void ReadCedar(JsonElement value)
        {
            foreach (var member in Members(value, "cedar"))
            {
                switch (member.Name)
                {
                    case "validate":
                        if (member.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            throw Wrong("cedar.validate", "true or false");
                        }

                        _config.CedarValidate = member.Value.GetBoolean();
                        break;
                    case "path":
                        var text = String(member.Value, "cedar.path");
                        _config.CedarPath = text.IndexOfAny(new[] { '/', '\\' }) >= 0 ? ResolvePath(text) : text;
                        break;
                    default:
                        throw Unknown("cedar", member.Name);
                }
            }
        }

        private IEnumerable<JsonProperty> Members(JsonElement element, string where)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw Wrong(where.Length == 0 ? "the config file" : where, "an object");
            }

            return element.EnumerateObject();
        }

        private IEnumerable<JsonElement> Array(JsonElement element, string where)
        {
            if (element.ValueKind != JsonValueKind.Array)
            {
                throw Wrong(where, "an array");
            }

            return element.EnumerateArray();
        }

        private string String(JsonElement element, string where)
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                throw Wrong(where, "a string");
            }

            var text = element.GetString()!;
            if (text.Length == 0)
            {
                throw Wrong(where, "a string that is not empty");
            }

            return text;
        }

        private int Percent(JsonElement element, string where)
        {
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number) && number >= 0 && number <= 100)
            {
                return number;
            }
            throw Wrong(where, "a whole number from 0 to 100");
        }
        private int Count(JsonElement element, string where)
        {
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number) && number >= 0)
            {
                return number;
            }

            throw Wrong(where, "a whole number that is 0 or more");
        }

        private string ResolvePath(string path) => Path.GetFullPath(path, _directory);

        private string Prefix() => $"The config file '{_display}': ";

        private ToolException Unknown(string where, string name) =>
            new($"{Prefix()}unknown key '{(where.Length == 0 ? name : where + "." + name)}'.");

        private ToolException Wrong(string where, string expected) =>
            new($"{Prefix()}'{where}' must be {expected}.");
    }
}
