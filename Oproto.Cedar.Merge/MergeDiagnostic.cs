namespace Oproto.Cedar.Merge;

/// <summary>One finding of a merge: an error that fails it, or a warning.</summary>
/// <param name="Code">The diagnostic code, one of the constants of <see cref="MergeCodes"/>, for example <c>CEDARM010</c>.</param>
/// <param name="Severity">Whether the finding fails the merge.</param>
/// <param name="Message">A sentence that says what is wrong.</param>
/// <param name="Sources">The names of the sources the finding is about. Empty when it is about no source.</param>
/// <param name="Path">
/// An RFC 6901 JSON Pointer into the merged schema or into the source file, with <c>~0</c> and <c>~1</c> escapes,
/// or null when the finding has no location.
/// </param>
public sealed record MergeDiagnostic(
    string Code,
    MergeSeverity Severity,
    string Message,
    IReadOnlyList<string> Sources,
    string? Path = null);
