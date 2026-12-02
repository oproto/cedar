using Microsoft.Build.Utilities;

namespace Oproto.Cedar.Build;

/// <summary>
/// Placeholder MSBuild task. It does nothing until the design settles.
/// </summary>
public sealed class CedarBuildTask : Microsoft.Build.Utilities.Task
{
    /// <inheritdoc />
    public override bool Execute() => true;
}
