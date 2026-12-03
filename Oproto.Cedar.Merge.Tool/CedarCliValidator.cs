using System.Diagnostics;

namespace Oproto.Cedar.Merge.Tool;

/// <summary>Runs <c>cedar validate</c> on a merged result.</summary>
internal static class CedarCliValidator
{
    /// <summary>
    /// Finds the Cedar CLI. A value with a directory part is a path (relative to the current directory) and must be a file.
    /// A bare name, or null for <c>cedar</c>, is looked up on PATH, with <c>.exe</c> added on Windows.
    /// </summary>
    /// <returns>The full path of the binary.</returns>
    /// <exception cref="ToolException">The binary was not found.</exception>
    public static string Resolve(string? configured)
    {
        var value = string.IsNullOrEmpty(configured) ? "cedar" : configured;
        if (value.IndexOfAny(new[] { '/', '\\' }) >= 0)
        {
            var full = Path.GetFullPath(value);
            if (File.Exists(full))
            {
                return full;
            }

            throw new ToolException($"The Cedar CLI '{value}' does not exist. Install it with 'cargo install cedar-policy-cli' or pass --cedar-path.");
        }

        var fileName = OperatingSystem.IsWindows() && !value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value + ".exe" : value;
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                // A malformed PATH entry is skipped.
            }
        }

        throw new ToolException($"The Cedar CLI '{fileName}' was not found on PATH. Install it with 'cargo install cedar-policy-cli' or pass --cedar-path.");
    }

    /// <summary>Validates the merged schema and policy statements with <c>cedar validate</c>.</summary>
    /// <returns>No diagnostic when Cedar accepts them, else one <see cref="MergeCodes.CedarValidation"/> error.</returns>
    /// <exception cref="ToolException">The binary could not be started or the temporary files could not be written.</exception>
    public static IReadOnlyList<MergeDiagnostic> Validate(string binary, string schemaJson, string policyStatements)
    {
        var directory = Path.Combine(Path.GetTempPath(), "cedar-merge-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            var schemaFile = Path.Combine(directory, "merged.cedarschema.json");
            var policiesFile = Path.Combine(directory, "merged.cedar");
            File.WriteAllText(schemaFile, schemaJson + "\n");
            File.WriteAllText(policiesFile, policyStatements.Length == 0 ? string.Empty : policyStatements + "\n");

            var start = new ProcessStartInfo(binary)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = false,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            start.ArgumentList.Add("validate");
            start.ArgumentList.Add("--schema");
            start.ArgumentList.Add(schemaFile);
            start.ArgumentList.Add("--schema-format");
            start.ArgumentList.Add("json");
            start.ArgumentList.Add("--policies");
            start.ArgumentList.Add(policiesFile);

            int exitCode;
            string stdout;
            string stderr;
            try
            {
                using var process = Process.Start(start)
                    ?? throw new ToolException($"Cannot start the Cedar CLI '{binary}'.");
                // Both streams are read at the same time so that a full pipe cannot block the child.
                var stdoutTask = process.StandardOutput.ReadToEndAsync();
                var stderrTask = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                Task.WaitAll(stdoutTask, stderrTask);
                exitCode = process.ExitCode;
                stdout = stdoutTask.Result;
                stderr = stderrTask.Result;
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                throw new ToolException($"Cannot start the Cedar CLI '{binary}': {e.Message}", e);
            }

            if (exitCode == 0)
            {
                return Array.Empty<MergeDiagnostic>();
            }

            var text = string.Join("\n", new[] { stdout.Trim(), stderr.Trim() }.Where(s => s.Length > 0))
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace(directory, "<temp>", StringComparison.Ordinal);
            var message = $"cedar validate failed with exit code {exitCode}." + (text.Length == 0 ? string.Empty : "\n" + text);
            return new[]
            {
                new MergeDiagnostic(MergeCodes.CedarValidation, MergeSeverity.Error, message, Array.Empty<string>()),
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot prepare the Cedar CLI run: {e.Message}", e);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The directory only holds temporary copies.
            }
        }
    }
}
