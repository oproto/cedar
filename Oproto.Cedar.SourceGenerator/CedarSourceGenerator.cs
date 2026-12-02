using Microsoft.CodeAnalysis;

namespace Oproto.Cedar.SourceGenerator;

/// <summary>
/// Placeholder generator. It emits no output until the design settles.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CedarSourceGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Placeholder: registers nothing and emits no output until the design settles.
    }
}
