using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Analysis;

/// <summary>
/// Reads the members that carry <c>[CedarPolicy]</c>. A <c>const string</c> field is a raw policy: its text is the statement,
/// and it is a template when it contains <c>?principal</c> or <c>?resource</c>. A static property or method that returns
/// <c>Policy</c> is a typed policy, which <see cref="PolicyTranslator"/> turns into Cedar text. The checks that need one member
/// run here (CEDAR009 to CEDAR012). The check that needs all policies (CEDAR006) runs when the pipeline combines the models.
/// </summary>
internal static class PolicyAnalyzer
{
    private const string NotAPolicy = "A policy is a const string field, or a static property or method that returns Policy";

    // The target of an attribute on a field is its declarator.
    public static bool IsPolicyDeclaration(SyntaxNode node, CancellationToken cancellationToken) =>
        node is VariableDeclaratorSyntax or PropertyDeclarationSyntax or MethodDeclarationSyntax;

    public static PolicyModel? Analyze(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.Attributes.IsDefaultOrEmpty)
        {
            return null;
        }

        var attribute = context.Attributes[0];
        var symbol = context.TargetSymbol;
        var location = LocationInfo.From(IdentifierLocation(context.TargetNode));
        var description = TypeMapper.ReadNamedString(attribute, CedarNames.PolicyDescriptionArgument);

        // Name = null declares nothing, so the member name is used.
        var pinned = TypeMapper.ReadNamedString(attribute, CedarNames.PolicyNameArgument);
        if (pinned is { Length: 0 })
        {
            return Problem(symbol.Name, description, location, ActionAnalyzer.ArgumentLocation(attribute, CedarNames.PolicyNameArgument, cancellationToken), "the policy name is empty", hint: false);
        }

        var name = pinned ?? symbol.Name;
        switch (symbol)
        {
            case IFieldSymbol field:
                return AnalyzeRaw(name, description, location, field);
            case IPropertySymbol property:
                return AnalyzeProperty(context, name, description, location, property, cancellationToken);
            case IMethodSymbol method:
                return AnalyzeMethod(context, name, description, location, method, cancellationToken);
            default:
                return Problem(name, description, location, location, NotAPolicy);
        }
    }

    // A raw policy: the text is kept as it is, apart from the line endings.
    private static PolicyModel AnalyzeRaw(string name, string? description, LocationInfo? location, IFieldSymbol field)
    {
        if (!field.IsConst || field.Type.SpecialType != SpecialType.System_String)
        {
            return Problem(name, description, location, location, "'" + field.Name + "' is not a const string field. " + NotAPolicy);
        }

        if (field.ConstantValue is not string text || string.IsNullOrWhiteSpace(text))
        {
            return Problem(name, description, location, location, "the policy text is empty");
        }

        var statement = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var isTemplate = statement.Contains("?principal") || statement.Contains("?resource");
        return new PolicyModel(name, isTemplate, statement, description, location, default);
    }

    // A typed policy as a property: static, of type Policy, with an expression body or an initializer.
    private static PolicyModel AnalyzeProperty(
        GeneratorAttributeSyntaxContext context,
        string name,
        string? description,
        LocationInfo? location,
        IPropertySymbol property,
        CancellationToken cancellationToken)
    {
        if (!property.IsStatic || property.IsIndexer)
        {
            return Problem(name, description, location, location, "'" + property.Name + "' is not a static property. " + NotAPolicy);
        }

        if (!IsPolicyType(property.Type))
        {
            return Problem(name, description, location, location, "'" + property.Name + "' does not have the type Policy. " + NotAPolicy);
        }

        var syntax = context.TargetNode as PropertyDeclarationSyntax;
        var expression = syntax?.ExpressionBody?.Expression ?? syntax?.Initializer?.Value;
        if (expression is null)
        {
            return Problem(name, description, location, location, "'" + property.Name + "' has no expression body (=> ...) and no initializer (= ...)");
        }

        return Translate(context, name, description, location, expression, cancellationToken);
    }

    // A typed policy as a method: static, without parameters or type parameters, returning Policy, with an expression body.
    private static PolicyModel AnalyzeMethod(
        GeneratorAttributeSyntaxContext context,
        string name,
        string? description,
        LocationInfo? location,
        IMethodSymbol method,
        CancellationToken cancellationToken)
    {
        if (!method.IsStatic || method.Parameters.Length != 0 || method.Arity != 0)
        {
            return Problem(name, description, location, location, "'" + method.Name + "' is not a static method without parameters or type parameters. " + NotAPolicy);
        }

        if (!IsPolicyType(method.ReturnType))
        {
            return Problem(name, description, location, location, "'" + method.Name + "' does not return Policy. " + NotAPolicy);
        }

        var expression = (context.TargetNode as MethodDeclarationSyntax)?.ExpressionBody?.Expression;
        if (expression is null)
        {
            return Problem(name, description, location, location, "'" + method.Name + "' has no expression body (=> ...)");
        }

        return Translate(context, name, description, location, expression, cancellationToken);
    }

    private static PolicyModel Translate(
        GeneratorAttributeSyntaxContext context,
        string name,
        string? description,
        LocationInfo? location,
        ExpressionSyntax expression,
        CancellationToken cancellationToken)
    {
        // A project without a namespace reports CEDAR001. The empty namespace only lets the translation run.
        var cedarNamespace = TypeAnalyzer.ReadNamespace(context.SemanticModel.Compilation, null, cancellationToken).Name ?? string.Empty;
        var translator = new PolicyTranslator(context.SemanticModel, cedarNamespace, name, cancellationToken);
        try
        {
            return new PolicyModel(name, false, translator.Translate(expression), description, location, default);
        }
        catch (PolicyProblem problem)
        {
            return new PolicyModel(name, false, null, description, location, new[] { problem.Diagnostic }.ToEquatableArray());
        }
    }

    // A policy with one problem has no statement. The diagnostic is reported at the given location (the member when it is null).
    private static PolicyModel Problem(string name, string? description, LocationInfo? location, LocationInfo? at, string reason, bool hint = true)
    {
        var message = hint ? reason + ". " + PolicyTranslator.RawTextHint : reason;
        var diagnostic = DiagnosticInfo.Create(Descriptors.UnsupportedPolicy, at ?? location, name, message);
        return new PolicyModel(name, false, null, description, location, new[] { diagnostic }.ToEquatableArray());
    }

    private static bool IsPolicyType(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: CedarNames.PolicyType } named
        && (named.Arity == 0 || named.Arity == 2)
        && TypeMapper.NamespaceName(named.ContainingNamespace) == CedarNames.LibraryNamespace;

    private static Location IdentifierLocation(SyntaxNode node) => node switch
    {
        VariableDeclaratorSyntax declarator => declarator.Identifier.GetLocation(),
        PropertyDeclarationSyntax property => property.Identifier.GetLocation(),
        MethodDeclarationSyntax method => method.Identifier.GetLocation(),
        _ => node.GetLocation(),
    };
}
