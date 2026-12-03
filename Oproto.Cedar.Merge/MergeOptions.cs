namespace Oproto.Cedar.Merge;

/// <summary>Options of <see cref="CedarMerger.Merge"/>.</summary>
public sealed class MergeOptions
{
    /// <summary>The target profile whose limits are checked last. The default is <see cref="TargetProfiles.VerifiedPermissions"/> with its default limits.</summary>
    public ITargetProfile Profile { get; init; } = TargetProfiles.VerifiedPermissions();
}
