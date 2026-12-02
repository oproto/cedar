using System.Reflection;

namespace Oproto.Cedar.Merge.Tool;

internal static class Program
{
    private const string PlaceholderMessage =
        "Oproto.Cedar.Merge.Tool is a pre-release placeholder. The merge is not implemented yet.";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 1 && args[0] == "--version")
        {
            var version = typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(Program).Assembly.GetName().Version?.ToString()
                ?? "unknown";
            output.WriteLine(version);
            return 0;
        }

        if (args.Length == 0 || (args.Length == 1 && (args[0] == "--help" || args[0] == "-h")))
        {
            output.WriteLine(PlaceholderMessage);
            return 0;
        }

        error.WriteLine(PlaceholderMessage);
        return 1;
    }
}
