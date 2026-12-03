namespace Oproto.Cedar.SourceGenerator;

/// <summary>The names of the pipeline steps, so tests can check which of them ran again after an edit.</summary>
internal static class TrackingNames
{
    public const string Entities = nameof(Entities);
    public const string Records = nameof(Records);
    public const string Externals = nameof(Externals);
    public const string Actions = nameof(Actions);
    public const string Policies = nameof(Policies);
    public const string Namespace = nameof(Namespace);
    public const string Fragment = nameof(Fragment);
}
