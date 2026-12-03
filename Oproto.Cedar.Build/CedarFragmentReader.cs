using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
namespace Oproto.Cedar.Build;
/// <summary>The const strings of <c>Oproto.Cedar.Generated.CedarFragment</c>.</summary>
internal sealed class CedarFragmentData
{
    public CedarFragmentData(string? @namespace, string? schemaJson, string? externalsJson, string? policiesJson)
    {
        Namespace = @namespace;
        SchemaJson = schemaJson;
        ExternalsJson = externalsJson;
        PoliciesJson = policiesJson;
    }
    public string? Namespace { get; }
    public string? SchemaJson { get; }
    public string? ExternalsJson { get; }
    /// <summary>The policy manifest, or null when the project has no policies (the const is absent).</summary>
    public string? PoliciesJson { get; }
}
/// <summary>What the reader found in a compiled assembly.</summary>
internal sealed class CedarFragmentReadResult
{
    public CedarFragmentReadResult(CedarFragmentData? fragment, bool hasCedarTypes)
    {
        Fragment = fragment;
        HasCedarTypes = hasCedarTypes;
    }
    /// <summary>The generated fragment, or null when the assembly has no <c>CedarFragment</c> type.</summary>
    public CedarFragmentData? Fragment { get; }
    /// <summary>True when a type of the assembly carries a Cedar entity, record, external, actions or policy attribute.</summary>
    public bool HasCedarTypes { get; }
}
/// <summary>
/// Reads the generated <c>CedarFragment</c> constants from a compiled assembly through its metadata.
/// The assembly is never loaded, so no code of the project runs.
/// </summary>
internal static class CedarFragmentReader
{
    private const string FragmentNamespace = "Oproto.Cedar.Generated";
    private const string FragmentTypeName = "CedarFragment";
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
        return new CedarFragmentReadResult(ReadFragment(reader), HasCedarTypes(reader));
    }
    private static CedarFragmentData? ReadFragment(MetadataReader reader)
    {
        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            if (!reader.StringComparer.Equals(type.Name, FragmentTypeName)
                || !reader.StringComparer.Equals(type.Namespace, FragmentNamespace))
            {
                continue;
            }
            string? ns = null, schema = null, externals = null, policies = null;
            foreach (var fieldHandle in type.GetFields())
            {
                var field = reader.GetFieldDefinition(fieldHandle);
                var value = ReadConstant(reader, field);
                var name = reader.GetString(field.Name);
                if (name == "Namespace") ns = value;
                else if (name == "SchemaJson") schema = value;
                else if (name == "ExternalsJson") externals = value;
                else if (name == "PoliciesJson") policies = value;
            }
            return new CedarFragmentData(ns, schema, externals, policies);
        }
        return null;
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
