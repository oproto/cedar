using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Emit;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Analysis;

/// <summary>
/// The first problem found in a typed policy. It carries the diagnostic that the policy reports. The translator stops at the
/// first problem, so one policy reports one diagnostic.
/// </summary>
internal sealed class PolicyProblem : Exception
{
    public PolicyProblem(DiagnosticInfo diagnostic)
        : base(diagnostic.Descriptor.Id)
    {
        Diagnostic = diagnostic;
    }

    public DiagnosticInfo Diagnostic { get; }
}

/// <summary>
/// Translates a typed policy, an expression built from <c>Policy.Permit</c> or <c>Policy.Forbid</c> with <c>When</c> and
/// <c>Unless</c> calls, into Cedar policy text. It reads the syntax tree for the shape of the expression and the semantic model
/// for what the names mean, so nothing is evaluated and nothing is read from a type of another assembly.
/// </summary>
internal sealed class PolicyTranslator
{
    /// <summary>The last sentence of every CEDAR009 message, except the one for an empty name.</summary>
    internal const string RawTextHint = "Use raw Cedar text ([CedarPolicy] on a const string) for this policy.";

    // Cedar precedence, lowest first: || then && then the relations (== != < <= > >= has) then unary operators then members.
    // A relation does not chain in Cedar, so the operands of a relation must be at least RelationOperand.
    private const int OrLevel = 1;
    private const int AndLevel = 2;
    private const int RelationLevel = 3;
    private const int RelationOperand = 4;
    private const int UnaryLevel = 6;
    private const int PrimaryLevel = 7;

    private readonly SemanticModel _model;
    private readonly IAssemblySymbol _assembly;
    private readonly string _namespace;
    private readonly string _policy;
    private readonly TypeMapper _mapper;
    private readonly CancellationToken _cancellationToken;

    // The parameters of the condition that is being translated, and why its context cannot be read (null when it can).
    private readonly List<KeyValuePair<IParameterSymbol, Role>> _parameters = new List<KeyValuePair<IParameterSymbol, Role>>();
    private string? _contextProblem;

    public PolicyTranslator(SemanticModel model, string cedarNamespace, string policyName, CancellationToken cancellationToken)
    {
        _model = model;
        _assembly = model.Compilation.Assembly;
        _namespace = cedarNamespace;
        _policy = policyName;
        _mapper = new TypeMapper(_assembly, new List<DiagnosticInfo>());
        _cancellationToken = cancellationToken;
    }

    private enum Role
    {
        Principal,
        Resource,
        Context,
    }

    private enum Kind
    {
        Boolean,
        Long,
        String,
        Entity,
        Set,
        Record,
    }

    /// <summary>The Cedar text of a typed policy. Throws <see cref="PolicyProblem"/> for the first thing that cannot be translated.</summary>
    public string Translate(ExpressionSyntax expression)
    {
        // The conditions come last in the source and are the outermost calls, so the chain is read from the end.
        var conditions = new List<KeyValuePair<InvocationExpressionSyntax, IMethodSymbol>>();
        var current = SkipParentheses(expression);
        InvocationExpressionSyntax root;
        IMethodSymbol rootMethod;
        while (true)
        {
            if (current is not InvocationExpressionSyntax invocation)
            {
                throw Unsupported(current, "a typed policy starts with Policy.Permit(...) or Policy.Forbid(...)");
            }

            var method = Method(invocation);
            if (IsLibraryMethod(method, CedarNames.PolicyType, 2, CedarNames.WhenMethod)
                || IsLibraryMethod(method, CedarNames.PolicyType, 2, CedarNames.UnlessMethod))
            {
                conditions.Add(new KeyValuePair<InvocationExpressionSyntax, IMethodSymbol>(invocation, method));
                if (invocation.Expression is not MemberAccessExpressionSyntax access)
                {
                    throw Unsupported(invocation, "a condition must be added with .When(...) or .Unless(...) to the policy before it");
                }

                current = SkipParentheses(access.Expression);
                continue;
            }

            if (IsLibraryMethod(method, CedarNames.PolicyType, 0, CedarNames.PermitMethod)
                || IsLibraryMethod(method, CedarNames.PolicyType, 0, CedarNames.ForbidMethod))
            {
                root = invocation;
                rootMethod = method;
                break;
            }

            throw Unsupported(invocation, "'" + Short(invocation) + "' is not part of a typed policy. A typed policy starts with Policy.Permit(...) or Policy.Forbid(...) and adds conditions with When and Unless");
        }

        conditions.Reverse();

        var arguments = MatchArguments(root, rootMethod);
        var principal = EntityScope(Required(arguments, CedarNames.PrincipalParameter, root), CedarNames.PrincipalVariable);
        var action = ActionScope(Required(arguments, CedarNames.ActionParameter, root), out var named);
        var resource = EntityScope(Required(arguments, CedarNames.ResourceParameter, root), CedarNames.ResourceVariable);

        var text = new StringBuilder();
        text.Append(rootMethod.Name == CedarNames.PermitMethod ? "permit (" : "forbid (").Append('\n');
        text.Append("    ").Append(principal).Append(",\n");
        text.Append("    ").Append(action).Append(",\n");
        text.Append("    ").Append(resource).Append('\n');
        text.Append(')');
        foreach (var condition in conditions)
        {
            var clause = Condition(condition.Key, condition.Value, named);
            text.Append('\n').Append(condition.Value.Name == CedarNames.WhenMethod ? "when" : "unless").Append(" { ").Append(clause).Append(" }");
        }

        text.Append(';');
        return text.ToString();
    }

    // ---- scope --------------------------------------------------------------------------------------------------

    // principal or resource: Any(), Is<T>(), In(parent), IsIn<T>(parent) or Equals(entity).
    private string EntityScope(ExpressionSyntax argument, string word)
    {
        var call = ScopeCall(argument, CedarNames.EntityScopeType, out var access, out var method);
        switch (method.Name)
        {
            case CedarNames.AnyMethod:
                return word;
            case CedarNames.IsMethod:
                return word + " is " + EntityName(method.TypeArguments[0], TypeArgumentNode(call, 0));
            case CedarNames.InMethod:
                return word + " in " + EntityUid(Argument(call, 0));
            case CedarNames.IsInMethod:
                return word + " is " + EntityName(method.TypeArguments[0], TypeArgumentNode(call, 0)) + " in " + EntityUid(Argument(call, 0));
            case CedarNames.EqualsMethod:
                return word + " == " + EntityUid(Argument(call, 0));
            default:
                throw Unsupported(access, "'" + method.Name + "' is not a scope method");
        }
    }

    // action: Any(), Equals(action) or In(actions). The actions that are named are remembered, because they decide whether the context can be read.
    private string ActionScope(ExpressionSyntax argument, out IReadOnlyList<ActionInfo> named)
    {
        named = Array.Empty<ActionInfo>();
        var call = ScopeCall(argument, CedarNames.ActionScopeType, out var access, out var method);
        switch (method.Name)
        {
            case CedarNames.AnyMethod:
                return CedarNames.ActionVariable;
            case CedarNames.EqualsMethod:
                var single = ResolveAction(Argument(call, 0));
                named = new[] { single };
                return CedarNames.ActionVariable + " == " + ActionUid(single);
            case CedarNames.InMethod:
                var arguments = call.ArgumentList.Arguments;
                if (arguments.Count == 0)
                {
                    throw Unsupported(call, "an action list needs at least one action");
                }
                // Order as written, a repeated action stays at its first position.
                var distinct = new List<ActionInfo>();
                foreach (var item in arguments)
                {
                    var action = ResolveAction(item.Expression);
                    if (!distinct.Exists(existing => existing.Name == action.Name))
                    {
                        distinct.Add(action);
                    }
                }
                named = distinct;
                return CedarNames.ActionVariable + " in [" + string.Join(", ", distinct.Select(ActionUid)) + "]";
            default:
                throw Unsupported(access, "'" + method.Name + "' is not a scope method");
        }
    }

    private string ActionUid(ActionInfo action) =>
        FragmentBuilder.Qualify(_namespace, CedarNames.ActionEntityType) + "::" + CedarString(action.Name);

    // A scope argument is a lambda with one parameter whose body is one call on that parameter, such as p => p.Is<User>().
    private InvocationExpressionSyntax ScopeCall(ExpressionSyntax argument, string scopeType, out MemberAccessExpressionSyntax access, out IMethodSymbol method)
    {
        var lambda = Lambda(argument);
        if (lambda.Parameters.Count != 1)
        {
            throw Unsupported(argument, "a scope lambda has exactly one parameter");
        }

        var body = SkipParentheses(lambda.Body);
        if (body is not InvocationExpressionSyntax call
            || call.Expression is not MemberAccessExpressionSyntax memberAccess
            || SkipParentheses(memberAccess.Expression) is not IdentifierNameSyntax receiver
            || !IsDeclaredBy(receiver, lambda.Parameters[0]))
        {
            throw Unsupported(body, "a scope is one call on the lambda parameter, such as p => p.Is<User>()");
        }

        method = Method(call);
        if (!IsLibraryType(method.ContainingType, scopeType, 0))
        {
            throw Unsupported(call, "'" + Short(call) + "' is not a scope method");
        }

        access = memberAccess;
        return call;
    }

    private bool IsDeclaredBy(IdentifierNameSyntax identifier, ParameterSyntax parameter) =>
        _model.GetSymbolInfo(identifier, _cancellationToken).Symbol is { } symbol
        && SymbolEqualityComparer.Default.Equals(symbol, _model.GetDeclaredSymbol(parameter, _cancellationToken));

    // The UID of Policy.Entity<T>("id"): Billing::Invoice::"id" for an entity of this project, the declared name for a stub.
    private string EntityUid(ExpressionSyntax argument)
    {
        var expression = SkipParentheses(argument);
        if (expression is not InvocationExpressionSyntax call || !IsLibraryMethod(Method(call), CedarNames.PolicyType, 0, CedarNames.EntityMethod))
        {
            throw Unsupported(expression, "an entity is written as Policy.Entity<T>(\"id\")");
        }

        var name = EntityName(Method(call).TypeArguments[0], TypeArgumentNode(call, 0));
        var id = call.ArgumentList.Arguments.Count == 1 ? _model.GetConstantValue(call.ArgumentList.Arguments[0].Expression, _cancellationToken) : default;
        if (!id.HasValue || id.Value is not string text)
        {
            throw Unsupported(call, "the id of Policy.Entity<T>(\"id\") must be a constant string");
        }

        return name + "::" + CedarString(text);
    }

    // The Cedar name of an entity type: Billing::Invoice for [CedarEntity], the declared name for [CedarExternal].
    private string EntityName(ITypeSymbol type, SyntaxNode node)
    {
        var entity = ActionAnalyzer.ResolveEntity(type, _assembly);
        if (entity is null)
        {
            throw new PolicyProblem(DiagnosticInfo.Create(Descriptors.PolicyTypeInvalid, LocationInfo.From(node.GetLocation()), _policy, TypeMapper.Display(type)));
        }

        return entity.IsLocal ? FragmentBuilder.Qualify(_namespace, entity.Name) : entity.Name;
    }

    // An action is a field that carries [CedarAction], in a type of this project that carries [CedarActions].
    private ActionInfo ResolveAction(ExpressionSyntax argument)
    {
        var expression = SkipParentheses(argument);
        if (_model.GetSymbolInfo(expression, _cancellationToken).Symbol is IFieldSymbol field
            && ActionAnalyzer.IsLocal(field.ContainingType, _assembly)
            && TypeMapper.FindAttribute(field, CedarNames.ActionAttribute) is not null
            && TypeMapper.FindAttribute(field.ContainingType, CedarNames.ActionsAttribute) is not null
            && ActionAnalyzer.TryReadActionName(field, out var name))
        {
            return new ActionInfo(name, ActionAnalyzer.ReadContextType(field));
        }

        throw new PolicyProblem(DiagnosticInfo.Create(Descriptors.ActionNotDeclared, LocationInfo.From(expression.GetLocation()), _policy, Short(expression)));
    }

    // ---- conditions ---------------------------------------------------------------------------------------------

    private string Condition(InvocationExpressionSyntax call, IMethodSymbol method, IReadOnlyList<ActionInfo> named)
    {
        var lambda = Lambda(Required(MatchArguments(call, method), CedarNames.ConditionParameter, call));
        if (lambda.Parameters.Count < 2 || lambda.Parameters.Count > 3)
        {
            throw Unsupported(lambda.Node, "a condition lambda has two parameters (principal and resource) or three (and the context)");
        }

        _parameters.Clear();
        for (var i = 0; i < lambda.Parameters.Count; i++)
        {
            if (_model.GetDeclaredSymbol(lambda.Parameters[i], _cancellationToken) is { } parameter)
            {
                _parameters.Add(new KeyValuePair<IParameterSymbol, Role>(parameter, (Role)i));
            }
        }

        _contextProblem = ContextProblem(call, named);
        var condition = TranslateOperand(lambda.Body);
        _parameters.Clear();
        return Require(condition, Kind.Boolean, lambda.Body, "a condition must be a boolean expression").Text;
    }

    // Why the context cannot be read: it needs named actions that all declare a context, and the type argument of
    // When<TContext> must be that type. Null when it can be read.
    private string? ContextProblem(InvocationExpressionSyntax call, IReadOnlyList<ActionInfo> named)
    {
        if (named.Count == 0)
        {
            return "the context can be read only when the action scope is Equals(<an action that declares a Context>)";
        }
        var given = TypeArgumentNode(call, 0) is TypeSyntax written ? _model.GetTypeInfo(written, _cancellationToken).Type : null;
        if (named.Count == 1)
        {
            var only = named[0];
            if (only.ContextType is null)
            {
                return "the action '" + only.Name + "' declares no Context";
            }
            if (given is null || !SymbolEqualityComparer.Default.Equals(given, only.ContextType))
            {
                return "the action '" + only.Name + "' declares the context '" + TypeMapper.Display(only.ContextType) + "', and When<TContext> must name that type";
            }
            return null;
        }
        var names = string.Join(", ", named.Select(action => "'" + action.Name + "'"));
        if (given is null || named.Any(action => action.ContextType is null || !SymbolEqualityComparer.Default.Equals(given, action.ContextType)))
        {
            return "the actions " + names + " do not all declare the context '" + (given is null ? "?" : TypeMapper.Display(given))
                + "' (an action without a Context or with another one). Use actions with one shared Context, or write the policy as raw text";
        }
        return null;
    }
    private Operand TranslateOperand(ExpressionSyntax syntax)
    {
        var expression = SkipParentheses(syntax);
        switch (expression.Kind())
        {
            case SyntaxKind.LogicalAndExpression:
                return Logical((BinaryExpressionSyntax)expression, "&&", AndLevel);
            case SyntaxKind.LogicalOrExpression:
                return Logical((BinaryExpressionSyntax)expression, "||", OrLevel);
            case SyntaxKind.LogicalNotExpression:
                var operand = (PrefixUnaryExpressionSyntax)expression;
                var inner = Require(TranslateOperand(operand.Operand), Kind.Boolean, operand.Operand, "'!' needs a boolean operand");
                return new Operand("!" + Wrap(inner, UnaryLevel), UnaryLevel, Kind.Boolean);
            case SyntaxKind.EqualsExpression:
                return Equality((BinaryExpressionSyntax)expression, "==");
            case SyntaxKind.NotEqualsExpression:
                return Equality((BinaryExpressionSyntax)expression, "!=");
            case SyntaxKind.LessThanExpression:
                return Ordering((BinaryExpressionSyntax)expression, "<");
            case SyntaxKind.LessThanOrEqualExpression:
                return Ordering((BinaryExpressionSyntax)expression, "<=");
            case SyntaxKind.GreaterThanExpression:
                return Ordering((BinaryExpressionSyntax)expression, ">");
            case SyntaxKind.GreaterThanOrEqualExpression:
                return Ordering((BinaryExpressionSyntax)expression, ">=");
        }

        var constant = _model.GetConstantValue(expression, _cancellationToken);
        if (constant.HasValue)
        {
            return Literal(expression, constant.Value);
        }

        switch (expression)
        {
            case IdentifierNameSyntax:
            case MemberAccessExpressionSyntax:
                return FromPath(ResolvePath(expression), expression);
            case InvocationExpressionSyntax call:
                return Call(call);
            default:
                throw Unsupported(expression, "'" + Short(expression) + "' is not supported in a condition");
        }
    }

    private Operand Logical(BinaryExpressionSyntax binary, string op, int level)
    {
        var left = Require(TranslateOperand(binary.Left), Kind.Boolean, binary.Left, "'" + op + "' needs boolean operands");
        var right = Require(TranslateOperand(binary.Right), Kind.Boolean, binary.Right, "'" + op + "' needs boolean operands");
        return new Operand(Wrap(left, level) + " " + op + " " + Wrap(right, level), level, Kind.Boolean);
    }

    // == and != compare two strings, two booleans, two Long values or two entities.
    private Operand Equality(BinaryExpressionSyntax binary, string op)
    {
        var left = TranslateOperand(binary.Left);
        var right = TranslateOperand(binary.Right);
        if (left.Kind == Kind.Set || left.Kind == Kind.Record || right.Kind == Kind.Set || right.Kind == Kind.Record)
        {
            throw Unsupported(binary, "'" + op + "' does not compare sets or records");
        }

        if (left.Kind != right.Kind)
        {
            throw Unsupported(binary, "'" + Short(binary) + "' compares a " + left.Kind + " with a " + right.Kind);
        }

        return new Operand(Wrap(left, RelationOperand) + " " + op + " " + Wrap(right, RelationOperand), RelationLevel, Kind.Boolean);
    }

    // < <= > >= compare two Long values.
    private Operand Ordering(BinaryExpressionSyntax binary, string op)
    {
        var left = TranslateOperand(binary.Left);
        var right = TranslateOperand(binary.Right);
        if (left.Kind != Kind.Long || right.Kind != Kind.Long)
        {
            throw Unsupported(binary, "'" + op + "' compares only two Long values, and '" + Short(binary) + "' does not");
        }

        return new Operand(Wrap(left, RelationOperand) + " " + op + " " + Wrap(right, RelationOperand), RelationLevel, Kind.Boolean);
    }

    private Operand Call(InvocationExpressionSyntax call)
    {
        var method = Method(call);
        if (IsLibraryMethod(method, CedarNames.PolicyType, 0, CedarNames.HasMethod))
        {
            return Has(call);
        }

        if (IsLibraryMethod(method, CedarNames.PolicyType, 0, CedarNames.EntityMethod))
        {
            return new Operand(EntityUid(call), PrimaryLevel, Kind.Entity);
        }

        if (method.Name == CedarNames.ContainsMethod && call.Expression is MemberAccessExpressionSyntax access)
        {
            if (call.ArgumentList.Arguments.Count != 1)
            {
                throw Unsupported(call, "Contains is supported with one argument, the element to look for");
            }

            return Contains(call, access);
        }

        throw Unsupported(call, "the call '" + Short(call) + "' is not supported. A condition can call only Contains, Policy.Has and Policy.Entity");
    }

    // Policy.Has(r.Notes) is "resource has Notes".
    private Operand Has(InvocationExpressionSyntax call)
    {
        if (call.ArgumentList.Arguments.Count != 1)
        {
            throw Unsupported(call, "Policy.Has takes one attribute, such as Policy.Has(r.Notes)");
        }

        var argument = call.ArgumentList.Arguments[0].Expression;
        var path = ResolvePath(argument);
        if (path.Root is not null && path.Attribute is null)
        {
            throw Unsupported(argument, "Policy.Has takes an attribute, such as Policy.Has(r.Notes)");
        }

        return new Operand(path.Receiver + " has " + (IsPlainName(path.Attribute!) ? path.Attribute! : CedarString(path.Attribute!)), RelationLevel, Kind.Boolean);
    }

    // r.Tags.Contains(x) is "resource.Tags.contains(x)". The receiver must be a set attribute.
    private Operand Contains(InvocationExpressionSyntax call, MemberAccessExpressionSyntax access)
    {
        var path = ResolvePath(access.Expression);
        if (path.Cedar is not SetTypeExpr set)
        {
            throw Unsupported(call, "Contains is supported on a set attribute only, and '" + Short(access.Expression) + "' is not one");
        }

        var element = ElementKind(set.Element, call);
        var argument = TranslateOperand(call.ArgumentList.Arguments[0].Expression);
        if (argument.Kind != element)
        {
            throw Unsupported(call, "'" + Short(call) + "' looks for a " + argument.Kind + " in a set of " + element + " values");
        }

        return new Operand(path.Text + ".contains(" + argument.Text + ")", PrimaryLevel, Kind.Boolean);
    }

    // ---- attribute paths ----------------------------------------------------------------------------------------

    // A path is a parameter of the condition, or an attribute read from a path.
    private PathValue ResolvePath(ExpressionSyntax syntax)
    {
        var expression = SkipParentheses(syntax);
        if (expression is IdentifierNameSyntax identifier)
        {
            if (_model.GetSymbolInfo(identifier, _cancellationToken).Symbol is IParameterSymbol parameter && TryRole(parameter, out var role))
            {
                return PathValue.ForParameter(role, parameter.Type);
            }

            throw Unsupported(expression, "'" + identifier.Identifier.ValueText + "' is not supported. A condition reads its own parameters, their [CedarAttribute] properties and constants");
        }

        if (expression is MemberAccessExpressionSyntax access && access.IsKind(SyntaxKind.SimpleMemberAccessExpression))
        {
            return Member(access, ResolvePath(access.Expression));
        }

        throw Unsupported(expression, "'" + Short(expression) + "' is not an attribute path such as r.Status");
    }

    private PathValue Member(MemberAccessExpressionSyntax access, PathValue receiver)
    {
        var name = access.Name.Identifier.ValueText;
        if (receiver.Cedar is PrimitiveTypeExpr or ExtensionTypeExpr or SetTypeExpr)
        {
            throw Unsupported(access, "'" + Short(access) + "' is not supported. Only entities and records have attributes");
        }

        if (receiver.Root == Role.Context && receiver.Attribute is null && _contextProblem is not null)
        {
            throw Unavailable(access, name, receiver.Type, _contextProblem);
        }

        var symbol = _model.GetSymbolInfo(access, _cancellationToken).Symbol;
        if (symbol is null)
        {
            throw Unavailable(access, name, receiver.Type, "the type has no property with this name");
        }

        if (symbol is not IPropertySymbol property || property.IsStatic)
        {
            throw Unsupported(access, "'" + Short(access) + "' is not an attribute");
        }

        if (receiver.Type is not INamedTypeSymbol owner)
        {
            throw Unavailable(access, name, receiver.Type, "'" + TypeMapper.Display(receiver.Type) + "' has no Cedar attributes");
        }

        if (!ActionAnalyzer.IsLocal(owner, _assembly))
        {
            throw Unavailable(access, name, owner, "'" + TypeMapper.Display(owner) + "' is declared in another assembly, and the Cedar attributes of other assemblies are not read");
        }

        ExportedProperty? exported = null;
        var root = TypeMapper.OriginalRoot(property);
        foreach (var candidate in TypeMapper.GetExportedProperties(owner, _assembly, TypeMapper.Flattens(owner), out _))
        {
            if (SymbolEqualityComparer.Default.Equals(TypeMapper.OriginalRoot(candidate.Symbol), root))
            {
                exported = candidate;
                break;
            }
        }

        if (exported is null)
        {
            throw Unavailable(access, name, owner, NotExported(owner, property));
        }

        var cedar = _mapper.MapAttributeType(property);
        if (cedar is null)
        {
            throw Unavailable(access, name, owner, "the property has no Cedar type, see the error on its declaration");
        }

        var attribute = TypeMapper.ReadNamedString(exported.Value.Data, "Name") ?? property.Name;
        var receiverText = receiver.Text;
        return PathValue.ForAttribute(receiverText, attribute, property.Type, cedar, receiver.Root);
    }

    private string NotExported(INamedTypeSymbol owner, IPropertySymbol property)
    {
        if (!TypeMapper.Flattens(owner) && TypeMapper.FindAttribute(owner, TypeMapper.CedarExternalName) is { } external)
        {
            return "the stub '" + TypeMapper.ReadExternalName(external) + "' does not declare it. Add the property to the stub with [CedarAttribute]";
        }

        if (!ActionAnalyzer.IsLocal(property.ContainingType, _assembly) && TypeMapper.IsMarked(property))
        {
            return "the property is declared on '" + TypeMapper.Display(property.ContainingType) + "' in another assembly, and the generator cannot read the base classes of '" + TypeMapper.Display(owner) + "', see the CEDAR013 error";
        }

        return "the property is not marked [CedarAttribute], so it is not part of the schema";
    }

    private Operand FromPath(PathValue path, SyntaxNode node)
    {
        if (path.Cedar is null)
        {
            // A parameter of the condition: principal and resource are entities, the context is a record.
            return new Operand(path.Text, PrimaryLevel, path.Root == Role.Context ? Kind.Record : Kind.Entity);
        }

        return new Operand(path.Text, PrimaryLevel, KindOf(path.Cedar, node, allowCollections: true));
    }

    // The kind of a Cedar type. The extension types have no typed form, so they end the translation.
    private Kind KindOf(CedarTypeExpr type, SyntaxNode node, bool allowCollections)
    {
        switch (type)
        {
            case PrimitiveTypeExpr { Name: "String" }:
                return Kind.String;
            case PrimitiveTypeExpr { Name: "Long" }:
                return Kind.Long;
            case PrimitiveTypeExpr { Name: "Boolean" }:
                return Kind.Boolean;
            case EntityRefExpr:
                return Kind.Entity;
            case SetTypeExpr when allowCollections:
                return Kind.Set;
            case CommonRefExpr or RecordTypeExpr when allowCollections:
                return Kind.Record;
            case ExtensionTypeExpr extension:
                throw Unsupported(node, "'" + Short(node) + "' is a Cedar " + extension.Name + " value, and the typed form supports no decimal, datetime, duration or ipaddr operands");
            default:
                throw Unsupported(node, "'" + Short(node) + "' is a set of sets or records, which the typed form does not support");
        }
    }

    private Kind ElementKind(CedarTypeExpr element, SyntaxNode node) => KindOf(element, node, allowCollections: false);

    // ---- constants ----------------------------------------------------------------------------------------------

    private Operand Literal(ExpressionSyntax node, object? value)
    {
        var type = _model.GetTypeInfo(node, _cancellationToken).Type;
        if (type is { TypeKind: TypeKind.Enum } enumType)
        {
            return EnumLiteral(node, enumType, value);
        }

        switch (value)
        {
            case null:
                throw Unsupported(node, "null is not supported. Use Policy.Has(attribute) to test that an optional attribute is present");
            case string text:
                return new Operand(CedarString(text), PrimaryLevel, Kind.String);
            case char character:
                return new Operand(CedarString(character.ToString()), PrimaryLevel, Kind.String);
            case bool flag:
                return new Operand(flag ? "true" : "false", PrimaryLevel, Kind.Boolean);
        }

        if (TryGetLong(value, out var number))
        {
            return new Operand(number.ToString(CultureInfo.InvariantCulture), number < 0 ? UnaryLevel : PrimaryLevel, Kind.Long);
        }

        throw Unsupported(node, "the constant '" + Short(node) + "' is not a string, a bool or an integer that fits a Cedar Long");
    }

    // A member of [CedarEnum(String)] is its name, a member of [CedarEnum(Long)] is its value.
    private Operand EnumLiteral(ExpressionSyntax node, ITypeSymbol enumType, object? value)
    {
        var representation = TypeMapper.EnumRepresentation(enumType);
        if (representation is null)
        {
            throw Unsupported(node, "the enum '" + TypeMapper.Display(enumType) + "' has no [CedarEnum] attribute");
        }

        if (representation == "Long")
        {
            if (!TryGetLong(value, out var number))
            {
                throw Unsupported(node, "the value of '" + Short(node) + "' does not fit a Cedar Long");
            }

            return new Operand(number.ToString(CultureInfo.InvariantCulture), number < 0 ? UnaryLevel : PrimaryLevel, Kind.Long);
        }

        string? name = null;
        if (_model.GetSymbolInfo(node, _cancellationToken).Symbol is IFieldSymbol { IsConst: true } member
            && SymbolEqualityComparer.Default.Equals(member.ContainingType, enumType))
        {
            name = member.Name;
        }
        else
        {
            foreach (var candidate in enumType.GetMembers())
            {
                if (candidate is IFieldSymbol { HasConstantValue: true } field && Equals(field.ConstantValue, value))
                {
                    name = field.Name;
                    break;
                }
            }
        }

        if (name is null)
        {
            throw Unsupported(node, "'" + Short(node) + "' is not a named member of '" + TypeMapper.Display(enumType) + "'");
        }

        return new Operand(CedarString(name), PrimaryLevel, Kind.String);
    }

    private static bool TryGetLong(object? value, out long result)
    {
        switch (value)
        {
            case sbyte number:
                result = number;
                return true;
            case byte number:
                result = number;
                return true;
            case short number:
                result = number;
                return true;
            case ushort number:
                result = number;
                return true;
            case int number:
                result = number;
                return true;
            case uint number:
                result = number;
                return true;
            case long number:
                result = number;
                return true;
            case ulong number when number <= long.MaxValue:
                result = (long)number;
                return true;
            default:
                result = 0;
                return false;
        }
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    /// <summary>A Cedar string literal. Backslash, quote and every control character are escaped, so the text stays on one line.</summary>
    internal static string CedarString(string value)
    {
        var text = new StringBuilder(value.Length + 2);
        text.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                default:
                    if (char.IsControl(c) || c == '\u2028' || c == '\u2029')
                    {
                        text.Append("\\u{").Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append('}');
                    }
                    else
                    {
                        text.Append(c);
                    }

                    break;
            }
        }

        text.Append('"');
        return text.ToString();
    }

    // An attribute name that can follow a dot: an identifier that is not a reserved word. Any other name is written in brackets.
    private static bool IsPlainName(string name)
    {
        if (name.Length == 0 || Array.IndexOf(CedarNames.ReservedWords, name) >= 0)
        {
            return false;
        }

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            var letter = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';
            if (!letter && !(i > 0 && c >= '0' && c <= '9'))
            {
                return false;
            }
        }

        return true;
    }

    private static string Wrap(Operand operand, int minimum) =>
        operand.Level < minimum ? "(" + operand.Text + ")" : operand.Text;

    private Operand Require(Operand operand, Kind kind, SyntaxNode node, string reason)
    {
        if (operand.Kind != kind)
        {
            throw Unsupported(node, reason);
        }

        return operand;
    }

    private static ExpressionSyntax SkipParentheses(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }

    private bool TryRole(IParameterSymbol parameter, out Role role)
    {
        foreach (var pair in _parameters)
        {
            if (SymbolEqualityComparer.Default.Equals(pair.Key, parameter))
            {
                role = pair.Value;
                return true;
            }
        }

        role = Role.Principal;
        return false;
    }

    // The method that a call binds to. A call with an error in one of its arguments has no symbol, but the compiler names the
    // methods that it tried. The one with as many type parameters as the call writes type arguments is the one meant, so a problem in
    // the policy is reported as well as the compiler error, instead of only a failure to resolve the call.
    private IMethodSymbol Method(InvocationExpressionSyntax call)
    {
        var info = _model.GetSymbolInfo(call, _cancellationToken);
        if (info.Symbol is IMethodSymbol method)
        {
            return method;
        }

        var written = WrittenTypeArguments(call);
        IMethodSymbol? chosen = null;
        foreach (var candidate in info.CandidateSymbols)
        {
            if (candidate is IMethodSymbol { } possible && possible.Arity == written)
            {
                if (chosen is not null)
                {
                    chosen = null;
                    break;
                }

                chosen = possible;
            }
        }

        return chosen ?? throw Unsupported(call, "the compiler could not resolve '" + Short(call) + "'");
    }

    private static int WrittenTypeArguments(InvocationExpressionSyntax call)
    {
        SimpleNameSyntax? name = call.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            SimpleNameSyntax simple => simple,
            _ => null,
        };
        return name is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments.Count : 0;
    }

    private static bool IsLibraryType(INamedTypeSymbol? type, string name, int arity) =>
        type is not null
        && type.Name == name
        && type.Arity == arity
        && TypeMapper.NamespaceName(type.ContainingNamespace) == CedarNames.LibraryNamespace;

    private static bool IsLibraryMethod(IMethodSymbol method, string type, int typeArity, string name) =>
        method.Name == name && IsLibraryType(method.ContainingType, type, typeArity);

    // The arguments of a call by parameter name, whether they were written by name or by position.
    private static Dictionary<string, ExpressionSyntax> MatchArguments(InvocationExpressionSyntax call, IMethodSymbol method)
    {
        var result = new Dictionary<string, ExpressionSyntax>(StringComparer.Ordinal);
        var arguments = call.ArgumentList.Arguments;
        for (var i = 0; i < arguments.Count; i++)
        {
            var name = arguments[i].NameColon?.Name.Identifier.ValueText ?? (i < method.Parameters.Length ? method.Parameters[i].Name : null);
            if (name is not null)
            {
                result[name] = arguments[i].Expression;
            }
        }

        return result;
    }

    private ExpressionSyntax Required(Dictionary<string, ExpressionSyntax> arguments, string name, SyntaxNode call)
    {
        if (arguments.TryGetValue(name, out var argument))
        {
            return argument;
        }

        throw Unsupported(call, "the '" + name + "' argument is missing");
    }

    private ExpressionSyntax Argument(InvocationExpressionSyntax call, int index)
    {
        if (index < call.ArgumentList.Arguments.Count)
        {
            return call.ArgumentList.Arguments[index].Expression;
        }

        throw Unsupported(call, "an argument is missing");
    }

    // The node of a type argument of a call, so a diagnostic points at the type. The call itself when it is not written there.
    private static SyntaxNode TypeArgumentNode(InvocationExpressionSyntax call, int index)
    {
        SimpleNameSyntax? name = call.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            SimpleNameSyntax simple => simple,
            _ => null,
        };
        return name is GenericNameSyntax generic && index < generic.TypeArgumentList.Arguments.Count
            ? generic.TypeArgumentList.Arguments[index]
            : call;
    }

    // A lambda argument, as its parameters and its expression body.
    private LambdaParts Lambda(ExpressionSyntax argument)
    {
        switch (SkipParentheses(argument))
        {
            case SimpleLambdaExpressionSyntax simple when simple.ExpressionBody is not null:
                return new LambdaParts(simple, new[] { simple.Parameter }, simple.ExpressionBody);
            case ParenthesizedLambdaExpressionSyntax parenthesized when parenthesized.ExpressionBody is not null:
                return new LambdaParts(parenthesized, parenthesized.ParameterList.Parameters.ToArray(), parenthesized.ExpressionBody);
            case LambdaExpressionSyntax block:
                throw Unsupported(block, "a lambda with a block body is not supported. Write an expression-bodied lambda");
            default:
                throw Unsupported(argument, "'" + Short(argument) + "' is not a lambda expression");
        }
    }

    private PolicyProblem Unsupported(SyntaxNode node, string reason) =>
        new PolicyProblem(DiagnosticInfo.Create(Descriptors.UnsupportedPolicy, LocationInfo.From(node.GetLocation()), _policy, reason + ". " + RawTextHint));

    private PolicyProblem Unavailable(SyntaxNode node, string attribute, ITypeSymbol type, string reason) =>
        new PolicyProblem(DiagnosticInfo.Create(Descriptors.PolicyAttributeUnavailable, LocationInfo.From(node.GetLocation()), _policy, attribute, TypeMapper.Display(type), reason));

    // The source text of a node on one line and at most 60 characters, for a message.
    private static string Short(SyntaxNode node)
    {
        var text = string.Join(" ", node.ToString().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 60 ? text : text.Substring(0, 57) + "...";
    }

    // ---- small value types --------------------------------------------------------------------------------------

    private sealed class ActionInfo
    {
        public ActionInfo(string name, ITypeSymbol? contextType)
        {
            Name = name;
            ContextType = contextType;
        }

        public string Name { get; }

        public ITypeSymbol? ContextType { get; }
    }

    private sealed class LambdaParts
    {
        public LambdaParts(SyntaxNode node, IReadOnlyList<ParameterSyntax> parameters, ExpressionSyntax body)
        {
            Node = node;
            Parameters = parameters;
            Body = body;
        }

        public SyntaxNode Node { get; }

        public IReadOnlyList<ParameterSyntax> Parameters { get; }

        public ExpressionSyntax Body { get; }
    }

    // A translated expression: its Cedar text, the precedence level of the outermost operator, and what it evaluates to.
    private sealed class Operand
    {
        public Operand(string text, int level, Kind kind)
        {
            Text = text;
            Level = level;
            Kind = kind;
        }

        public string Text { get; }

        public int Level { get; }

        public Kind Kind { get; }
    }

    // A parameter of the condition (Cedar is null, Attribute is null) or an attribute read from a path.
    private sealed class PathValue
    {
        private PathValue(string text, string receiver, string? attribute, ITypeSymbol type, CedarTypeExpr? cedar, Role? root)
        {
            Text = text;
            Receiver = receiver;
            Attribute = attribute;
            Type = type;
            Cedar = cedar;
            Root = root;
        }

        /// <summary>The Cedar text of the path: <c>resource.BillTo.City</c>.</summary>
        public string Text { get; }

        /// <summary>The Cedar text of the path without its last attribute: <c>resource.BillTo</c>.</summary>
        public string Receiver { get; }

        /// <summary>The Cedar name of the last attribute, or null for a parameter.</summary>
        public string? Attribute { get; }

        /// <summary>The C# type of the value, which decides what its attributes are.</summary>
        public ITypeSymbol Type { get; }

        public CedarTypeExpr? Cedar { get; }

        /// <summary>The parameter that the path starts at.</summary>
        public Role? Root { get; }

        public static PathValue ForParameter(Role role, ITypeSymbol type)
        {
            var word = role == Role.Principal ? CedarNames.PrincipalVariable : role == Role.Resource ? CedarNames.ResourceVariable : CedarNames.ContextVariable;
            return new PathValue(word, word, null, type, null, role);
        }

        public static PathValue ForAttribute(string receiver, string attribute, ITypeSymbol type, CedarTypeExpr cedar, Role? root) =>
            new PathValue(receiver + (IsPlainName(attribute) ? "." + attribute : "[" + CedarString(attribute) + "]"), receiver, attribute, type, cedar, root);
    }
}
