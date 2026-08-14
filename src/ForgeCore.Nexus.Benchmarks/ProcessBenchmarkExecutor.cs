using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ForgeCore.Nexus.Benchmarks;

public sealed record ProcessExecutionResult(
    int ExitCode,
    TimeSpan Duration,
    string StandardOutput,
    string StandardError);

public sealed partial class ProcessBenchmarkExecutor
{
    private const int MaxLoggedArgumentLength = 256;
    private readonly ILogger<ProcessBenchmarkExecutor> _logger;

    public ProcessBenchmarkExecutor()
        : this(NullLogger<ProcessBenchmarkExecutor>.Instance)
    {
    }

    public ProcessBenchmarkExecutor(ILogger<ProcessBenchmarkExecutor> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public async Task<ProcessExecutionResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        string? workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(arguments);

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
                ? Environment.CurrentDirectory
                : workingDirectory
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        BenchmarkProcessStarting(
            _logger,
            executablePath,
            startInfo.WorkingDirectory,
            FormatArguments(arguments));

        using var process = new Process { StartInfo = startInfo };
        var stopwatch = Stopwatch.StartNew();

        if (!process.Start())
        {
            BenchmarkProcessFailedToStart(_logger, executablePath);
            throw new InvalidOperationException($"Failed to start benchmark executable '{executablePath}'.");
        }

        BenchmarkProcessStarted(_logger, executablePath, process.Id);

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                BenchmarkProcessKilling(_logger, executablePath, process.Id);
                process.Kill(entireProcessTree: true);
            }

            throw;
        }
        finally
        {
            stopwatch.Stop();
        }

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        BenchmarkProcessCompleted(
            _logger,
            executablePath,
            process.ExitCode,
            stopwatch.Elapsed.TotalSeconds,
            stdout.Length,
            stderr.Length);

        return new ProcessExecutionResult(
            process.ExitCode,
            stopwatch.Elapsed,
            stdout,
            stderr);
    }

    private static string FormatArguments(IReadOnlyList<string> arguments)
    {
        var formatted = new List<string>(arguments.Count);
        var redactNext = false;
        foreach (var argument in arguments)
        {
            if (redactNext)
            {
                formatted.Add("[redacted]");
                redactNext = false;
                continue;
            }

            if (IsSensitiveSwitch(argument))
            {
                formatted.Add(RedactSensitiveSwitch(argument));
                redactNext = !argument.Contains('=');
                continue;
            }

            if (LooksLikeRawSecret(argument))
            {
                formatted.Add("[redacted]");
                continue;
            }

            formatted.Add(FormatArgument(argument));
        }

        return string.Join(" ", formatted);
    }

    private static string FormatArgument(string argument)
    {
        if (string.IsNullOrEmpty(argument))
        {
            return "\"\"";
        }

        var display = argument.Length > MaxLoggedArgumentLength
            ? argument[..MaxLoggedArgumentLength] + "..."
            : argument;
        return display.Contains(' ')
            ? "\"" + display.Replace("\"", "\\\"") + "\""
            : display;
    }

    private static bool IsSensitiveSwitch(string argument) =>
        argument.StartsWith("--api-key", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("--api_key", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("--token", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("--password", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("--secret", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("/api-key", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("/token", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("/password", StringComparison.OrdinalIgnoreCase) ||
        argument.StartsWith("/secret", StringComparison.OrdinalIgnoreCase);

    private static string RedactSensitiveSwitch(string argument)
    {
        var separatorIndex = argument.IndexOf('=');
        return separatorIndex >= 0
            ? argument[..(separatorIndex + 1)] + "[redacted]"
            : argument;
    }

    private static bool LooksLikeRawSecret(string argument) =>
        argument.Contains("github_pat_", StringComparison.OrdinalIgnoreCase) ||
        argument.Contains("bearer ", StringComparison.OrdinalIgnoreCase);

    [LoggerMessage(EventId = 1100, Level = LogLevel.Information, Message = "Benchmark process starting: executable={ExecutablePath}, workingDirectory={WorkingDirectory}, arguments={Arguments}.")]
    private static partial void BenchmarkProcessStarting(ILogger logger, string executablePath, string workingDirectory, string arguments);

    [LoggerMessage(EventId = 1101, Level = LogLevel.Information, Message = "Benchmark process started: executable={ExecutablePath}, processId={ProcessId}.")]
    private static partial void BenchmarkProcessStarted(ILogger logger, string executablePath, int processId);

    [LoggerMessage(EventId = 1102, Level = LogLevel.Information, Message = "Benchmark process completed: executable={ExecutablePath}, exitCode={ExitCode}, durationSeconds={DurationSeconds}, stdoutCharacters={StdoutCharacters}, stderrCharacters={StderrCharacters}.")]
    private static partial void BenchmarkProcessCompleted(ILogger logger, string executablePath, int exitCode, double durationSeconds, int stdoutCharacters, int stderrCharacters);

    [LoggerMessage(EventId = 1103, Level = LogLevel.Warning, Message = "Benchmark process failed to start: executable={ExecutablePath}.")]
    private static partial void BenchmarkProcessFailedToStart(ILogger logger, string executablePath);

    [LoggerMessage(EventId = 1104, Level = LogLevel.Warning, Message = "Benchmark process cancellation requested; killing process tree: executable={ExecutablePath}, processId={ProcessId}.")]
    private static partial void BenchmarkProcessKilling(ILogger logger, string executablePath, int processId);
}
