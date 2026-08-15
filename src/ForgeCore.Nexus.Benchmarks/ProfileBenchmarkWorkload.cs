using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ForgeCore.Nexus.Benchmarks;

public sealed partial class ProfileBenchmarkWorkload : IBenchmarkWorkload
{
    private readonly BenchmarkProfile _profile;
    private readonly ProcessBenchmarkExecutor _processExecutor;
    private readonly ILogger<ProfileBenchmarkWorkload> _logger;

    public ProfileBenchmarkWorkload(
        BenchmarkProfile profile,
        ProcessBenchmarkExecutor processExecutor)
        : this(profile, processExecutor, NullLogger<ProfileBenchmarkWorkload>.Instance)
    {
    }

    public ProfileBenchmarkWorkload(
        BenchmarkProfile profile,
        ProcessBenchmarkExecutor processExecutor,
        ILogger<ProfileBenchmarkWorkload> logger)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(processExecutor);
        ArgumentNullException.ThrowIfNull(logger);

        _profile = profile;
        _processExecutor = processExecutor;
        _logger = logger;
        Definition = profile.Definition;
    }

    public BenchmarkDefinition Definition { get; }

    public Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(_profile.ToolPath))
        {
            ProfileValidationFailed(_logger, Definition.Id, "A benchmark tool is required.");
            return Task.FromResult(BenchmarkValidationResult.Failure("A benchmark tool is required."));
        }

        ProfileValidationSucceeded(_logger, Definition.Id, _profile.ToolPath);
        return Task.FromResult(BenchmarkValidationResult.Success);
    }

    public async Task<BenchmarkTrialResult> ExecuteTrialAsync(
        Guid runId,
        int trialNumber,
        bool isWarmup,
        CancellationToken cancellationToken)
    {
        var result = await _processExecutor.RunAsync(
            _profile.ToolPath,
            _profile.ToolArguments,
            _profile.ToolDirectory,
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            ProfileTrialProcessFailed(
                _logger,
                runId,
                Definition.Id,
                trialNumber,
                isWarmup,
                result.ExitCode,
                result.StandardOutput.Length,
                result.StandardError.Length);

            return new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                false,
                result.Duration,
                new Dictionary<string, double>(),
                result.ExitCode,
                result.StandardOutput,
                result.StandardError,
                $"Benchmark tool returned code {result.ExitCode}.");
        }

        var metrics = new Dictionary<string, double>(_profile.ParseResults(result.StandardOutput), StringComparer.OrdinalIgnoreCase)
        {
            ["duration_seconds"] = result.Duration.TotalSeconds
        };
        var succeeded = metrics.ContainsKey(Definition.PrimaryMetricKey);

        ProfileTrialParsed(
            _logger,
            runId,
            Definition.Id,
            trialNumber,
            isWarmup,
            metrics.Count,
            Definition.PrimaryMetricKey,
            succeeded);

        if (!succeeded)
        {
            ProfileTrialParseFailed(
                _logger,
                runId,
                Definition.Id,
                trialNumber,
                Definition.PrimaryMetricKey,
                result.StandardOutput.Length);
        }

        return new BenchmarkTrialResult(
            trialNumber,
            isWarmup,
            succeeded,
            result.Duration,
            metrics,
            result.ExitCode,
            result.StandardOutput,
            result.StandardError,
            succeeded ? null : "ForgeCore could not parse the primary benchmark metric.");
    }

    [LoggerMessage(EventId = 1200, Level = LogLevel.Information, Message = "Profile benchmark validation succeeded for {BenchmarkId}: toolPath={ToolPath}.")]
    private static partial void ProfileValidationSucceeded(ILogger logger, string benchmarkId, string toolPath);

    [LoggerMessage(EventId = 1201, Level = LogLevel.Warning, Message = "Profile benchmark validation failed for {BenchmarkId}: {ValidationError}")]
    private static partial void ProfileValidationFailed(ILogger logger, string benchmarkId, string validationError);

    [LoggerMessage(EventId = 1202, Level = LogLevel.Warning, Message = "Profile benchmark process failed for run {RunId}, benchmark {BenchmarkId}, trial {TrialNumber}, isWarmup={IsWarmup}: exitCode={ExitCode}, stdoutCharacters={StdoutCharacters}, stderrCharacters={StderrCharacters}.")]
    private static partial void ProfileTrialProcessFailed(ILogger logger, Guid runId, string benchmarkId, int trialNumber, bool isWarmup, int exitCode, int stdoutCharacters, int stderrCharacters);

    [LoggerMessage(EventId = 1203, Level = LogLevel.Information, Message = "Profile benchmark parsed trial for run {RunId}, benchmark {BenchmarkId}, trial {TrialNumber}, isWarmup={IsWarmup}: metricCount={MetricCount}, primaryMetricKey={PrimaryMetricKey}, primaryMetricPresent={PrimaryMetricPresent}.")]
    private static partial void ProfileTrialParsed(ILogger logger, Guid runId, string benchmarkId, int trialNumber, bool isWarmup, int metricCount, string primaryMetricKey, bool primaryMetricPresent);

    [LoggerMessage(EventId = 1204, Level = LogLevel.Warning, Message = "Profile benchmark parse failed for run {RunId}, benchmark {BenchmarkId}, trial {TrialNumber}: primaryMetricKey={PrimaryMetricKey}, stdoutCharacters={StdoutCharacters}.")]
    private static partial void ProfileTrialParseFailed(ILogger logger, Guid runId, string benchmarkId, int trialNumber, string primaryMetricKey, int stdoutCharacters);
}
