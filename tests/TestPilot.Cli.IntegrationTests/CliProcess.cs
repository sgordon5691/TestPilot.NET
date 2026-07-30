using System.Diagnostics;

namespace TestPilot.Cli.IntegrationTests;

/// <summary>
/// Spawns the real, built TestPilot.Cli.dll (copied alongside this test assembly via the
/// ProjectReference) as a subprocess - exercising argument parsing, DI wiring, and exit codes
/// exactly as a user would invoke them, rather than calling into Cli internals in-process.
/// </summary>
internal static class CliProcess
{
    private static readonly string CliDllPath = Path.Combine(AppContext.BaseDirectory, "TestPilot.Cli.dll");

    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TestPilot.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
            ?? throw new InvalidOperationException("Could not locate repository root (TestPilot.slnx not found).");
    }

    public static Task<(int ExitCode, string StdOut, string StdErr)> RunAsync(string? workingDirectory, params string[] args)
        => RunDotnetAsync(workingDirectory, [CliDllPath, .. args]);

    public static Task<(int ExitCode, string StdOut, string StdErr)> RunDotnetAsync(string? workingDirectory, params string[] args)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory ?? AppContext.BaseDirectory,
        };

        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        return RunAsync(startInfo);
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunAsync(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start '{startInfo.FileName}'.");

        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        return (process.ExitCode, await stdOutTask, await stdErrTask);
    }
}
