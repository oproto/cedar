using System.Reflection;
using Oproto.Cedar.Merge.Tool.CommandLine;

namespace Oproto.Cedar.Merge.Tool;

internal static class Program
{
    internal const string HelpText = """
        cedar-merge merges the Cedar schema and policy fragments of several projects into one schema and one
        policy manifest, and checks the result against a target profile (Amazon Verified Permissions).

        Usage:
          cedar-merge merge [options]
          cedar-merge --help | -h
          cedar-merge --version

        Options of 'merge' (a value option also accepts --name=value):
          -i, --input <folder>        Folder to search recursively for fragment files. Repeatable.
          -c, --config <file>         JSON config file. Relative paths in it are resolved against its folder.
              --exclude <glob>        Skip files whose path relative to the input folder matches. Repeatable.
                                      '*' and '?' stay inside a path segment, '**' spans segments.
              --profile <name>        Target profile. Default and only value: verified-permissions.
              --output-dir <dir>      Write merged.cedarschema.json, merged.cedarpolicies.json and
                                      merge-report.json to this folder.
              --schema-out <file>     Merged schema file.
              --policies-out <file>   Merged policy manifest file.
              --report-out <file>     Report file.
              --put-schema-out <file> Input file for 'aws verifiedpermissions put-schema'. Written only when given.
              --max-schema-bytes <n>  Profile limit, default 100000.
              --max-namespaces <n>    Profile limit, default 100.
              --max-policy-bytes <n>  Profile limit, default 10000.
              --max-templates <n>     Profile limit, default 40.
              --max-policy-name-length <n>  Profile limit, default 145.
              --schema-size-warning-percent <n>  Warn from this percent of the schema limit, 0 to 100, default 80, 0 turns it off.
              --cedar-validate        Run 'cedar validate' on the merged result.
              --cedar-path <file>     The Cedar CLI binary. Default: 'cedar' on PATH.
          -h, --help                  Show this text.

        A command-line value overrides the config file. --input and --exclude replace the config lists.
        At least one output must be configured.

        Config file (JSON, unknown keys are errors):
          { "profile": "verified-permissions",
            "inputs": ["fragments"],
            "sources": [{ "name": "billing", "path": "billing/bin/cedar" }],
            "exclude": ["**/obj/**"],
            "output": { "directory": "out", "putSchema": "out/put-schema.json" },
            "limits": { "maxSchemaBytes": 100000, "maxNamespaces": 100, "maxPolicyBytes": 10000, "maxTemplates": 40, "maxPolicyNameLength": 145, "schemaSizeWarningPercent": 80 },
            "cedar": { "validate": true } }
        See docs/merge/cli.md for the full reference.

        Exit codes:
          0  The merge succeeded (warnings are allowed).
          1  The merge has errors. Only the report is written, when a report file is configured.
          2  Usage or I/O error. Nothing is written.
        """;

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            var arguments = MergeArguments.Parse(args);
            switch (arguments.Command)
            {
                case CommandKind.Help:
                    output.WriteLine(HelpText.Replace("\r\n", "\n", StringComparison.Ordinal));
                    return 0;
                case CommandKind.Version:
                    output.WriteLine(GetVersion());
                    return 0;
                default:
                    return MergeCommand.Execute(arguments, output, error);
            }
        }
        catch (ToolException e)
        {
            error.WriteLine("error: " + e.Message);
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error.WriteLine("error: " + e.Message);
            return 2;
        }
    }

    private static string GetVersion() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(Program).Assembly.GetName().Version?.ToString()
        ?? "unknown";
}
