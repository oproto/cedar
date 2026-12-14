using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Oproto.Cedar.SourceGenerator.Analysis;
using Oproto.Cedar.SourceGenerator.Emit;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator;

/// <summary>
/// Turns the Cedar attributes of a project into a Cedar JSON schema fragment, a file of external references and, when the
/// project declares policies, a policy manifest. A generator cannot write files, so the documents are exposed as constants of
/// the generated class <c>CedarFragment</c>. Its namespace is <c>&lt;AssemblyName&gt;.Cedar.Generated</c> unless the MSBuild property
/// <c>CedarGeneratedNamespace</c> sets another one, so two assemblies never declare the same type. Build or CI code writes them to disk.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CedarSourceGenerator : IIncrementalGenerator
{
    private const string EntityAttribute = "Oproto.Cedar.CedarEntityAttribute";
    private const string RecordAttribute = "Oproto.Cedar.CedarRecordAttribute";
    private const string ExternalAttribute = "Oproto.Cedar.CedarExternalAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var entities = Declarations(context, EntityAttribute, IsTypeDeclaration, TypeAnalyzer.AnalyzeEntity, TrackingNames.Entities);
        var records = Declarations(context, RecordAttribute, IsTypeDeclaration, TypeAnalyzer.AnalyzeRecord, TrackingNames.Records);
        var externals = Declarations(context, ExternalAttribute, IsTypeDeclaration, TypeAnalyzer.AnalyzeExternal, TrackingNames.Externals);
        var actions = Declarations(context, CedarNames.ActionsAttributeMetadataName, IsActionContainerDeclaration, ActionAnalyzer.Analyze, TrackingNames.Actions);
        var policies = Declarations(context, CedarNames.PolicyAttributeMetadataName, PolicyAnalyzer.IsPolicyDeclaration, PolicyAnalyzer.Analyze, TrackingNames.Policies);

        // The namespace is an assembly attribute, so it comes from the compilation. The MSBuild property CedarGeneratedNamespace comes
        // from the analyzer config options. Selecting a value-equatable result keeps the steps after it cached while neither changes.
        var namespaceInfo = context.CompilationProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (input, cancellationToken) =>
            {
                input.Right.GlobalOptions.TryGetValue(GeneratedNamespaceRules.OptionKey, out var generatedNamespace);
                return TypeAnalyzer.ReadNamespace(input.Left, generatedNamespace, cancellationToken);
            })
            .WithTrackingName(TrackingNames.Namespace);

        var fragment = entities
            .Combine(records)
            .Combine(externals)
            .Combine(actions)
            .Combine(policies)
            .Combine(namespaceInfo)
            .Select(static (input, _) =>
            {
                // Each Combine nests the earlier result as its left side.
                var (((((entityModels, recordModels), externalModels), actionModels), policyModels), ns) = input;
                return FragmentBuilder.Build(entityModels, recordModels, externalModels, actionModels, policyModels, ns);
            })
            .WithTrackingName(TrackingNames.Fragment);

        context.RegisterSourceOutput(fragment, static (productionContext, result) =>
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                productionContext.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            // No source when there is nothing to emit or an error was found.
            if (result.SchemaJson is null || result.ExternalsJson is null || result.Namespace is null || result.GeneratedNamespace is null)
            {
                return;
            }

            productionContext.AddSource(
                "CedarFragment.g.cs",
                SourceText.From(RenderSource(result.GeneratedNamespace, result.Namespace, result.SchemaJson, result.ExternalsJson, result.PoliciesJson), Encoding.UTF8));
            if (!result.Actions.IsEmpty)
            {
                productionContext.AddSource(CedarNames.ActionNamesFile, SourceText.From(RenderActionNames(result.GeneratedNamespace, result.Actions), Encoding.UTF8));
            }
            if (result.TypeNames is not null)
            {
                productionContext.AddSource(CedarNames.TypeNamesFile, SourceText.From(RenderTypeNames(result.GeneratedNamespace, result.TypeNames), Encoding.UTF8));
            }
        });
    }

    private static bool IsTypeDeclaration(SyntaxNode node, CancellationToken cancellationToken) => node is TypeDeclarationSyntax;
    // [CedarActions] can also be put on an enum.
    private static bool IsActionContainerDeclaration(SyntaxNode node, CancellationToken cancellationToken) =>
        node is TypeDeclarationSyntax or EnumDeclarationSyntax;
    private static IncrementalValueProvider<EquatableArray<TModel>> Declarations<TModel>(
        IncrementalGeneratorInitializationContext context,
        string attributeName,
        Func<SyntaxNode, CancellationToken, bool> predicate,
        Func<GeneratorAttributeSyntaxContext, CancellationToken, TModel?> analyze,
        string trackingName)
        where TModel : class =>
        context.SyntaxProvider
            .ForAttributeWithMetadataName(
                attributeName,
                predicate,
                analyze)
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(trackingName)
            .Collect()
            .Select(static (models, _) => models.ToEquatableArray());

    // The strings are C# verbatim literals, not raw string literals, so the generated code compiles for any consumer LangVersion.
    // PoliciesJson is written only when the project has a policy, so a project without one has the same output as before.
    private static string RenderSource(string generatedNamespace, string ns, string schemaJson, string externalsJson, string? policiesJson)
    {
        var source = new StringBuilder();
        source.Append("// <auto-generated/>\n");
        source.Append("namespace ").Append(generatedNamespace).Append('\n');
        source.Append("{\n");
        source.Append("    /// <summary>The schema fragment and the external references of this project, generated by Oproto.Cedar.</summary>\n");
        source.Append("    internal static class CedarFragment\n");
        source.Append("    {\n");
        source.Append("        /// <summary>The Cedar namespace of this project.</summary>\n");
        source.Append("        public const string Namespace = ").Append(Literal(ns)).Append(";\n");
        source.Append("        /// <summary>The Cedar JSON schema fragment. <c>cedar validate</c> reads it as is.</summary>\n");
        source.Append("        public const string SchemaJson = ").Append(Literal(schemaJson)).Append(";\n");
        source.Append("        /// <summary>The types this project refers to and another project defines. Only the merge tool reads it.</summary>\n");
        source.Append("        public const string ExternalsJson = ").Append(Literal(externalsJson)).Append(";\n");
        if (policiesJson is not null)
        {
            source.Append("        /// <summary>The policies of this project: the name, kind and Cedar text of each. Only the build task reads it.</summary>\n");
            source.Append("        public const string ").Append(CedarNames.PoliciesJsonConstant).Append(" = ").Append(Literal(policiesJson)).Append(";\n");
        }
        source.Append("    }\n");
        source.Append("}\n");
        return source.ToString();
    }

    // One nested class per [CedarActions] type, one constant per action. Both declaration styles end up here, so code can
    // refer to an action by the same kind of name whatever the style is.
    private static string RenderActionNames(string generatedNamespace, EquatableArray<ActionModel> actions)
    {
        var source = new StringBuilder();
        source.Append("// <auto-generated/>\n");
        source.Append("namespace ").Append(generatedNamespace).Append('\n');
        source.Append("{\n");
        source.Append("    /// <summary>The Cedar action names of this project, one nested class per type marked with [CedarActions]. Generated by Oproto.Cedar.</summary>\n");
        source.Append("    internal static class ").Append(CedarNames.ActionNamesClass).Append('\n');
        source.Append("    {\n");
        var first = true;
        foreach (var container in actions.GroupBy(action => action.DeclaringType).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            if (!first)
            {
                source.Append('\n');
            }
            first = false;
            source.Append("        /// <summary>The actions of <c>").Append(container.Key).Append("</c>.</summary>\n");
            source.Append("        internal static class ").Append(Identifier(container.Key)).Append('\n');
            source.Append("        {\n");
            foreach (var action in container.OrderBy(action => action.MemberName, StringComparer.Ordinal))
            {
                source.Append("            /// <summary>The Cedar name of the action <c>").Append(action.MemberName).Append("</c>.</summary>\n");
                source.Append("            public const string ").Append(Identifier(action.MemberName)).Append(" = ").Append(Literal(action.Name)).Append(";\n");
            }
            source.Append("        }\n");
        }
        source.Append("    }\n");
        source.Append("}\n");
        return source.ToString();
    }
    // The qualified Cedar names of the types, so that code does not repeat them as strings. A nested class is written only when
    // it has a member, and ActionType is always written.
    private static string RenderTypeNames(string generatedNamespace, TypeNamesModel names)
    {
        var source = new StringBuilder();
        source.Append("// <auto-generated/>\n");
        source.Append("namespace ").Append(generatedNamespace).Append('\n');
        source.Append("{\n");
        source.Append("    /// <summary>The qualified Cedar type names of this project. Generated by Oproto.Cedar.</summary>\n");
        source.Append("    internal static class ").Append(CedarNames.TypeNamesClass).Append('\n');
        source.Append("    {\n");
        if (!names.Entities.IsEmpty)
        {
            AppendTypeNameClass(source, CedarNames.EntitiesClass, "The entity types and the external stubs.", names.Entities);
            source.Append('\n');
        }
        if (!names.CommonTypes.IsEmpty)
        {
            AppendTypeNameClass(source, CedarNames.CommonTypesClass, "The common types, one for each record.", names.CommonTypes);
            source.Append('\n');
        }
        source.Append("        /// <summary>The qualified Cedar type of the actions.</summary>\n");
        source.Append("        public const string ").Append(CedarNames.ActionTypeConstant).Append(" = ").Append(Literal(names.ActionType)).Append(";\n");
        source.Append("    }\n");
        source.Append("}\n");
        return source.ToString();
    }
    private static void AppendTypeNameClass(StringBuilder source, string className, string summary, EquatableArray<TypeNameEntry> entries)
    {
        source.Append("        /// <summary>").Append(summary).Append("</summary>\n");
        source.Append("        internal static class ").Append(className).Append('\n');
        source.Append("        {\n");
        foreach (var entry in entries)
        {
            source.Append("            /// <summary>The qualified Cedar name of the type <c>").Append(entry.MemberName).Append("</c>.</summary>\n");
            source.Append("            public const string ").Append(Identifier(entry.MemberName)).Append(" = ").Append(Literal(entry.QualifiedName)).Append(";\n");
        }
        source.Append("        }\n");
    }
    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
    private static string Literal(string value) => "@\"" + value.Replace("\"", "\"\"") + "\"";
}
