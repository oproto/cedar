namespace Oproto.Cedar;

/// <summary>
/// A reference to one entity, created by <see cref="Policy.Entity{T}(string)"/>. It is inert: the source generator reads the
/// call from the syntax tree and writes the entity UID.
/// </summary>
/// <typeparam name="T">The <see cref="CedarEntityAttribute"/> or <see cref="CedarExternalAttribute"/> type of the entity.</typeparam>
public sealed class EntityRef<T>
{
    internal EntityRef(string id)
    {
        Id = id;
    }

    /// <summary>
    /// Gets the entity id that was passed to <see cref="Policy.Entity{T}(string)"/>.
    /// </summary>
    public string Id { get; }
}

/// <summary>
/// The constraint on the principal or the resource of a policy scope. The type argument is the entity type that
/// conditions see as the principal or resource parameter.
/// </summary>
/// <typeparam name="T">The entity type of the constraint, or <see cref="object"/> when the scope does not name one.</typeparam>
public sealed class ScopeClause<T>
{
    internal ScopeClause()
    {
    }
}

/// <summary>
/// The constraint on the action of a policy scope.
/// </summary>
public sealed class ActionClause
{
    internal ActionClause()
    {
    }
}

/// <summary>
/// The builder of the principal and resource constraints of a policy scope. Every method is inert.
/// </summary>
public sealed class EntityScope
{
    internal EntityScope()
    {
    }

    /// <summary>
    /// No constraint: <c>principal</c> or <c>resource</c>.
    /// </summary>
    /// <returns>The clause.</returns>
    public ScopeClause<object> Any() => new();

    /// <summary>
    /// Constrains the type: <c>principal is T</c>.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <returns>The clause.</returns>
    public ScopeClause<T> Is<T>() => new();

    /// <summary>
    /// Constrains the membership: <c>principal in E</c>.
    /// </summary>
    /// <typeparam name="TParent">The entity type of the parent.</typeparam>
    /// <param name="parent">The parent entity.</param>
    /// <returns>The clause.</returns>
    public ScopeClause<object> In<TParent>(EntityRef<TParent> parent) => new();

    /// <summary>
    /// Constrains the type and the membership: <c>principal is T in E</c>.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <typeparam name="TParent">The entity type of the parent.</typeparam>
    /// <param name="parent">The parent entity.</param>
    /// <returns>The clause.</returns>
    public ScopeClause<T> IsIn<T, TParent>(EntityRef<TParent> parent) => new();

    /// <summary>
    /// Constrains the scope to one entity: <c>principal == E</c>.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <param name="entity">The entity.</param>
    /// <returns>The clause.</returns>
    public ScopeClause<T> Equals<T>(EntityRef<T> entity) => new();
}

/// <summary>
/// The builder of the action constraint of a policy scope. Every method is inert.
/// </summary>
public sealed class ActionScope
{
    internal ActionScope()
    {
    }

    /// <summary>
    /// No constraint: <c>action</c>.
    /// </summary>
    /// <returns>The clause.</returns>
    public ActionClause Any() => new();

    /// <summary>
    /// Constrains the scope to one action: <c>action == Ns::Action::"name"</c>.
    /// </summary>
    /// <param name="action">A constant that is marked with <see cref="CedarActionAttribute"/>.</param>
    /// <returns>The clause.</returns>
    public ActionClause Equals(string action) => new();

    /// <summary>
    /// Constrains the scope to one action: <c>action == Ns::Action::"name"</c>.
    /// </summary>
    /// <param name="action">An enum member that is marked with <see cref="CedarActionAttribute"/>.</param>
    /// <returns>The clause.</returns>
    public ActionClause Equals(Enum action) => new();

    /// <summary>
    /// Constrains the scope to a set of actions: <c>action in [Ns::Action::"a", Ns::Action::"b"]</c>. One policy covers all of them.
    /// </summary>
    /// <param name="actions">Constants and enum members that are marked with <see cref="CedarActionAttribute"/>. Both kinds may be mixed. The list needs at least one action. A repeated action counts once. <c>When&lt;TContext&gt;</c> reads the context only when every action declares the same <c>Context</c>.</param>
    /// <returns>The clause.</returns>
    public ActionClause In(params object[] actions) => new();
}
