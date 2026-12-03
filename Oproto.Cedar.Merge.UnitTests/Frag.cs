using System.Text;

namespace Oproto.Cedar.Merge.UnitTests;

/// <summary>Builds small fragment texts for the tests.</summary>
internal static class Frag
{
    public const string Str = "{\"type\":\"String\"}";

    public static string Schema(params string[] namespaces) => "{" + string.Join(",", namespaces) + "}";

    public static string Ns(string name, string entities = "", string commons = "", string actions = "")
    {
        var builder = new StringBuilder();
        builder.Append('"').Append(name).Append("\":{\"entityTypes\":{").Append(entities).Append("},\"actions\":{").Append(actions).Append('}');
        if (commons.Length > 0)
        {
            builder.Append(",\"commonTypes\":{").Append(commons).Append('}');
        }

        return builder.Append('}').ToString();
    }

    public static string Entity(string name, string? memberOf = null, string attributes = "")
    {
        var parents = memberOf == null ? string.Empty : "\"memberOfTypes\":[" + memberOf + "],";
        return "\"" + name + "\":{" + parents + "\"shape\":{\"type\":\"Record\",\"attributes\":{" + attributes + "}}}";
    }

    public static string Attr(string name, string type) => "\"" + name + "\":" + type;

    public static string Common(string name, string attributes) =>
        "\"" + name + "\":{\"type\":\"Record\",\"attributes\":{" + attributes + "}}";

    public static string Act(string name, string principals, string resources, string? contextType = null)
    {
        var context = contextType == null ? string.Empty : ",\"context\":{\"type\":\"" + contextType + "\"}";
        return "\"" + name + "\":{\"appliesTo\":{\"principalTypes\":[" + principals + "],\"resourceTypes\":[" + resources + "]" + context + "}}";
    }

    public static string Names(params string[] names) => string.Join(",", names.Select(n => "\"" + n + "\""));

    public static string Stub(string name, string? attributes = null) =>
        "{\"name\":\"" + name + "\"" + (attributes == null ? string.Empty : ",\"attributes\":{" + attributes + "}") + "}";

    public static string Externals(string ns, string assembly, params string[] stubs) =>
        "{\"formatVersion\":1,\"assembly\":\"" + assembly + "\",\"namespace\":\"" + ns + "\",\"externalTypes\":[" + string.Join(",", stubs) + "]}";

    public static string Policy(string name, string kind, string statement, string? description = null) =>
        "{\"name\":\"" + name + "\",\"kind\":\"" + kind + "\"" +
        (description == null ? string.Empty : ",\"description\":\"" + description + "\"") +
        ",\"statement\":\"" + statement + "\"}";

    public static string Policies(string ns, string assembly, params string[] policies) =>
        "{\"formatVersion\":1,\"assembly\":\"" + assembly + "\",\"namespace\":\"" + ns + "\",\"policies\":[" + string.Join(",", policies) + "]}";

    /// <summary>A source whose externals file has no stubs. The namespace of the externals file is the source name.</summary>
    public static FragmentSource Source(string name, string schema, string? policies = null, string? externals = null, string? assemblyName = null) =>
        new FragmentSource(name, schema, externals ?? Externals(name, name), policies, assemblyName);

    public static MergeResult Run(params FragmentSource[] sources) => CedarMerger.Merge(sources);

    public static MergeResult Run(ITargetProfile profile, params FragmentSource[] sources) =>
        CedarMerger.Merge(sources, new MergeOptions { Profile = profile });
}
