namespace Oproto.Cedar.Merge;

/// <summary>
/// The rules that depend on the system that receives the merged schema and policies. The merge calls
/// <see cref="Check"/> last, when nothing else failed. A new profile needs no change to the merge code.
/// </summary>
public interface ITargetProfile
{
    /// <summary>The name of the profile, as shown in the report.</summary>
    string Name { get; }

    /// <summary>Checks the merged result.</summary>
    /// <param name="input">The facts about the merged result.</param>
    /// <returns>The findings, empty when there are none.</returns>
    IReadOnlyList<MergeDiagnostic> Check(ProfileInput input);
}
