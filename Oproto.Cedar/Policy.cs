namespace Oproto.Cedar;

/// <summary>
/// Describes a Cedar policy in C#. A policy is a static property or method that returns the result of
/// <see cref="Permit{TPrincipal, TResource}"/> or <see cref="Forbid{TPrincipal, TResource}"/> and carries
/// <see cref="CedarPolicyAttribute"/>. The source generator translates the expression into Cedar text at build time.
/// The objects are inert at run time: no method records or evaluates its arguments.
/// </summary>
public abstract class Policy
{
    internal Policy()
    {
    }

    /// <summary>
    /// Starts a <c>permit</c> policy.
    /// </summary>
    /// <typeparam name="TPrincipal">The principal type, inferred from <paramref name="principal"/>.</typeparam>
    /// <typeparam name="TResource">The resource type, inferred from <paramref name="resource"/>.</typeparam>
    /// <param name="principal">The principal constraint.</param>
    /// <param name="action">The action constraint.</param>
    /// <param name="resource">The resource constraint.</param>
    /// <returns>The policy, to which conditions can be added.</returns>
    public static Policy<TPrincipal, TResource> Permit<TPrincipal, TResource>(
        Func<EntityScope, ScopeClause<TPrincipal>> principal,
        Func<ActionScope, ActionClause> action,
        Func<EntityScope, ScopeClause<TResource>> resource) => new();

    /// <summary>
    /// Starts a <c>forbid</c> policy.
    /// </summary>
    /// <typeparam name="TPrincipal">The principal type, inferred from <paramref name="principal"/>.</typeparam>
    /// <typeparam name="TResource">The resource type, inferred from <paramref name="resource"/>.</typeparam>
    /// <param name="principal">The principal constraint.</param>
    /// <param name="action">The action constraint.</param>
    /// <param name="resource">The resource constraint.</param>
    /// <returns>The policy, to which conditions can be added.</returns>
    public static Policy<TPrincipal, TResource> Forbid<TPrincipal, TResource>(
        Func<EntityScope, ScopeClause<TPrincipal>> principal,
        Func<ActionScope, ActionClause> action,
        Func<EntityScope, ScopeClause<TResource>> resource) => new();

    /// <summary>
    /// Names one entity, for example <c>Policy.Entity&lt;GroupRef&gt;("finance")</c> for <c>Identity::Group::"finance"</c>.
    /// </summary>
    /// <typeparam name="T">The <see cref="CedarEntityAttribute"/> or <see cref="CedarExternalAttribute"/> type of the entity.</typeparam>
    /// <param name="id">The entity id. It must be a constant.</param>
    /// <returns>The entity reference.</returns>
    public static EntityRef<T> Entity<T>(string id) => new(id);

    /// <summary>
    /// Tests that an optional attribute is present, as in <c>resource has Notes</c>. Use it only in a condition.
    /// </summary>
    /// <typeparam name="T">The type of the attribute.</typeparam>
    /// <param name="attribute">The attribute, for example <c>resource.Notes</c>.</param>
    /// <returns>Always <see langword="false"/>, because the policy is never evaluated in C#.</returns>
    public static bool Has<T>(T attribute) => false;
}

/// <summary>
/// A policy with typed principal and resource. The type arguments are the entity types that the scope names, so a condition
/// can read their <see cref="CedarAttributeAttribute"/> properties.
/// </summary>
/// <typeparam name="TPrincipal">The principal type.</typeparam>
/// <typeparam name="TResource">The resource type.</typeparam>
public sealed class Policy<TPrincipal, TResource> : Policy
{
    internal Policy()
    {
    }

    /// <summary>
    /// Adds a <c>when</c> clause. Each call writes one clause, in call order.
    /// </summary>
    /// <param name="condition">The condition, as an expression-bodied lambda.</param>
    /// <returns>The policy.</returns>
    public Policy<TPrincipal, TResource> When(Func<TPrincipal, TResource, bool> condition) => new();

    /// <summary>
    /// Adds a <c>when</c> clause that can read the context of the action.
    /// </summary>
    /// <typeparam name="TContext">The <see cref="CedarRecordAttribute"/> type that the action declares as its context.</typeparam>
    /// <param name="condition">The condition, as an expression-bodied lambda.</param>
    /// <returns>The policy.</returns>
    public Policy<TPrincipal, TResource> When<TContext>(Func<TPrincipal, TResource, TContext, bool> condition) => new();

    /// <summary>
    /// Adds an <c>unless</c> clause. Each call writes one clause, in call order.
    /// </summary>
    /// <param name="condition">The condition, as an expression-bodied lambda.</param>
    /// <returns>The policy.</returns>
    public Policy<TPrincipal, TResource> Unless(Func<TPrincipal, TResource, bool> condition) => new();

    /// <summary>
    /// Adds an <c>unless</c> clause that can read the context of the action.
    /// </summary>
    /// <typeparam name="TContext">The <see cref="CedarRecordAttribute"/> type that the action declares as its context.</typeparam>
    /// <param name="condition">The condition, as an expression-bodied lambda.</param>
    /// <returns>The policy.</returns>
    public Policy<TPrincipal, TResource> Unless<TContext>(Func<TPrincipal, TResource, TContext, bool> condition) => new();
}
