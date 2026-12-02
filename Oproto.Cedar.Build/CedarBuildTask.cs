using Microsoft.Build.Utilities;

namespace Oproto.Cedar.Build;

/// <summary>
/// Placeholder MSBuild task. It does nothing until the design settles.
/// </summary>
/// <remarks>
/// The type is public because MSBuild can only load public task classes. The project is not packaged.
/// </remarks>
public sealed class CedarBuildTask : Microsoft.Build.Utilities.Task
{
    /// <inheritdoc />
    public override bool Execute() => true;
}
