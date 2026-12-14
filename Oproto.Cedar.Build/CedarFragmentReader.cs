using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
namespace Oproto.Cedar.Build;
/// <summary>The const strings of the generated <c>CedarFragment</c> class.</summary>
internal sealed class CedarFragmentData
{
    public CedarFragmentData(string? @namespace, string? schemaJson, string? externalsJson, string? policiesJson, string? generatedNamespace = null)
    {
        GeneratedNamespace = generatedNamespace;
        Namespace = @namespace;
        SchemaJson = schemaJson;
        ExternalsJson = externalsJson;
        PoliciesJson = policiesJson;
    }
    /// <summary>The C# namespace of the <c>CedarFragment</c> class, <c>&lt;AssemblyName&gt;.Cedar.Generated</c> unless the project sets another.</summary>
    public string? GeneratedNamespace { get; }
    /// <summary>The Cedar namespace of the project (the <c>Namespace</c> constant).</summary>
    public string? Namespace { get; }
    public string? SchemaJson { get; }
    public string? ExternalsJson { get; }
    /// <summary>The policy manifest, or null when the project has no policies (the const is absent).</summary>
    public string? PoliciesJson { get; }
}
/// <summary>What the reader found in a compiled assembly.</summary>
internal sealed class CedarFragmentReadResult
{
    public CedarFragmentReadResult(IReadOnlyList<CedarFragmentData> fragments, bool hasCedarTypes)
    {
        Fragments = fragments;
        HasCedarTypes = hasCedarTypes;
    }
    /// <summary>Every <c>CedarFragment</c> class of the assembly, whatever its namespace. The generator emits one.</summary>
    public IReadOnlyList<CedarFragmentData> Fragments { get; }
    /// <summary>The generated fragment, or null when the assembly has no <c>CedarFragment</c> class or has more than one.</summary>
    public CedarFragmentData? Fragment => Fragments.Count == 1 ? Fragments[0] : null;
    /// <summary>True when a type of the assembly carries a Cedar entity, record, external, actions or policy attribute.</summary>
    public bool HasCedarTypes { get; }
}
/// <summary>
/// Reads the generated <c>CedarFragment</c> constants from a compiled assembly through its metadata.
/// The class is found by its name in any namespace, because the generator puts it in a namespace of the assembly
/// (<c>&lt;AssemblyName&gt;.Cedar.Generated</c> by default). The assembly is never loaded, so no code of the project runs.
/// </summary>
internal static class CedarFragmentReader
{
    private const string FragmentTypeName = "CedarFragment";
    // A class that is named CedarFragment but has none of the four constants is the project's own and is not the generated one.
    private const string AttributeNamespace = "Oproto.Cedar";
    private static readonly string[] CedarTypeAttributes =
    {
        "CedarEntityAttribute",
        "CedarRecordAttribute",
        "CedarExternalAttribute",
        "CedarActionsAttribute",
        "CedarPolicyAttribute",
    };
    /// <exception cref="BadImageFormatException">The file is not a managed assembly.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static CedarFragmentReadResult Read(string assemblyPath)
    {
        using var stream = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var peReader = new PEReader(stream);
        if (!peReader.HasMetadata)
        {
            throw new BadImageFormatException("The file has no .NET metadata.", assemblyPath);
        }
        var reader = peReader.GetMetadataReader();
        return new CedarFragmentReadResult(ReadFragments(reader), HasCedarTypes(reader));
    }
    private static List<CedarFragmentData> ReadFragments(MetadataReader reader)
    {
        var fragments = new List<CedarFragmentData>();
        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            // A nested type is never the generated class.
            if (!reader.StringComparer.Equals(type.Name, FragmentTypeName) || !type.GetDeclaringType().IsNil)
            {
                continue;
            }
            string? ns = null, schema = null, externals = null, policies = null;
            var isFragment = false;
            foreach (var fieldHandle in type.GetFields())
            {
                var field = reader.GetFieldDefinition(fieldHandle);
                var value = ReadConstant(reader, field);
                var name = reader.GetString(field.Name);
                if (name == "Namespace") { ns = value; isFragment = true; }
                else if (name == "SchemaJson") { schema = value; isFragment = true; }
                else if (name == "ExternalsJson") { externals = value; isFragment = true; }
                else if (name == "PoliciesJson") { policies = value; isFragment = true; }
            }
            if (isFragment)
            {
                fragments.Add(new CedarFragmentData(ns, schema, externals, policies, reader.GetString(type.Namespace)));
            }
        }
        return fragments;
    }
    private static string? ReadConstant(MetadataReader reader, FieldDefinition field)
    {
        var constantHandle = field.GetDefaultValue();
        if (constantHandle.IsNil)
        {
            return null;
        }
        var constant = reader.GetConstant(constantHandle);
        return reader.GetBlobReader(constant.Value).ReadConstant(constant.TypeCode) as string;
    }
    private static bool HasCedarTypes(MetadataReader reader)
    {
        foreach (var handle in reader.CustomAttributes)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference)
            {
                continue;
            }
            var member = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            if (member.Parent.Kind != HandleKind.TypeReference)
            {
                continue;
            }
            var parent = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
            if (!reader.StringComparer.Equals(parent.Namespace, AttributeNamespace))
            {
                continue;
            }
            foreach (var name in CedarTypeAttributes)
            {
                if (reader.StringComparer.Equals(parent.Name, name))
                {
                    return true;
                }
            }
        }
        return false;
    }
}
