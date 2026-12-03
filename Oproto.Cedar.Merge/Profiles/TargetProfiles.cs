namespace Oproto.Cedar.Merge;

/// <summary>The registry of the target profiles. It is the only place that lists them.</summary>
public static class TargetProfiles
{
    private static readonly string[] ProfileNames = { VerifiedPermissionsProfile.ProfileName };

    /// <summary>The names of the profiles.</summary>
    public static IReadOnlyList<string> Names => ProfileNames;

    /// <summary>Creates the Verified Permissions profile.</summary>
    /// <param name="limits">The limits, or null for <see cref="ProfileLimits.Default"/>.</param>
    /// <returns>The profile.</returns>
    public static ITargetProfile VerifiedPermissions(ProfileLimits? limits = null) => new VerifiedPermissionsProfile(limits);

    /// <summary>Finds a profile by name. The comparison ignores case.</summary>
    /// <param name="name">The profile name, one of <see cref="Names"/>.</param>
    /// <param name="limits">The limits for the profile, or null for its defaults.</param>
    /// <returns>The profile, or null when the name is unknown.</returns>
    public static ITargetProfile? Find(string name, ProfileLimits? limits = null)
    {
        if (string.Equals(name, VerifiedPermissionsProfile.ProfileName, StringComparison.OrdinalIgnoreCase))
        {
            return VerifiedPermissions(limits);
        }

        return null;
    }
}
