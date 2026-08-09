using System.Globalization;
using System.Text.Json;
using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Configuration;

/// <summary>
/// Proves the complete Stage 2 transaction path against a Nexus-owned state file.
/// It never reads or writes Ollama, Codex, GPU, driver, service, or OS settings.
/// </summary>
public sealed class SandboxConfigurationAdapter : IConfigurationAdapter
{
    public const string AdapterId = "nexus-sandbox";
    public const string ModelStoragePathKey = "runtime.model-storage-path";
    public const string ContextTargetKey = "runtime.context-target";
    public const string KeepAliveKey = "runtime.keep-alive";
    public const string ParallelRequestsKey = "runtime.parallel-requests";
    public const string VisibleGpusKey = "runtime.visible-gpus";
    public const string LocalEndpointKey = "runtime.local-endpoint";
    public const string SelectedModelKey = "runtime.selected-model";
    public const string CodexProfileKey = "agent.codex-profile";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _rootDirectory;
    private readonly string _backupDirectory;
    private readonly string _stateFilePath;

    public SandboxConfigurationAdapter(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _rootDirectory = Path.GetFullPath(rootDirectory);
        _backupDirectory = Path.Combine(_rootDirectory, "backups");
        _stateFilePath = Path.Combine(_rootDirectory, "effective-settings.json");
    }

    public string Id => AdapterId;

    public string StateFilePath => _stateFilePath;

    public IReadOnlyCollection<ConfigurationSettingCapability> Capabilities { get; } =
    [
        new(ModelStoragePathKey, "runtime-config"),
        new(ContextTargetKey, "runtime-config"),
        new(KeepAliveKey, "runtime-config"),
        new(ParallelRequestsKey, "runtime-config"),
        new(VisibleGpusKey, "runtime-config"),
        new(LocalEndpointKey, "runtime-config"),
        new(SelectedModelKey, "runtime-config"),
        new(CodexProfileKey, "agent-config")
    ];

    public Task<ConfigurationPreflightResult> PreflightAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_rootDirectory);
        Directory.CreateDirectory(_backupDirectory);

        foreach (var change in changeSet.Changes)
        {
            var error = ValidateSetting(change);
            if (error is not null)
            {
                return Task.FromResult(ConfigurationPreflightResult.Failure(error));
            }
        }

        return Task.FromResult(ConfigurationPreflightResult.Success(
            "Sandbox directory is writable and all requested values are valid."));
    }

    public async Task<ConfigurationBackup> BackupAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_backupDirectory);
        var backupPath = Path.Combine(_backupDirectory, $"{changeSet.Id:D}.json");
        if (File.Exists(backupPath))
        {
            throw new InvalidOperationException("A backup already exists for this transaction.");
        }

        if (File.Exists(_stateFilePath))
        {
            await using var source = new FileStream(
                _stateFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                65_536,
                useAsync: true);
            await using var destination = new FileStream(
                backupPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                65_536,
                useAsync: true);
            await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
            return new ConfigurationBackup(
                Guid.NewGuid(),
                true,
                backupPath,
                DateTimeOffset.UtcNow);
        }

        await File.WriteAllTextAsync(backupPath, "{}", cancellationToken).ConfigureAwait(false);
        return new ConfigurationBackup(
            Guid.NewGuid(),
            false,
            backupPath,
            DateTimeOffset.UtcNow);
    }

    public async Task ApplyAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        var settings = await ReadStateAsync(cancellationToken).ConfigureAwait(false);
        foreach (var change in changeSet.Changes)
        {
            settings[change.Key] = change.RequestedValue;
        }

        await WriteStateAtomicallyAsync(settings, cancellationToken).ConfigureAwait(false);
    }

    public ConfigurationRestartRequirement GetRestartRequirement(ConfigurationChangeSet changeSet)
    {
        var capabilities = Capabilities.ToDictionary(
            capability => capability.Key,
            StringComparer.OrdinalIgnoreCase);
        return changeSet.Changes.Any(change =>
                capabilities.TryGetValue(change.Key, out var capability) && capability.RequiresRestart)
            ? ConfigurationRestartRequirement.Adapter
            : ConfigurationRestartRequirement.None;
    }

    public Task RestartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyDictionary<string, string?>> ReadbackAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        var state = await ReadStateAsync(cancellationToken).ConfigureAwait(false);
        return changeSet.Changes.ToDictionary(
            change => change.Key,
            change => state.TryGetValue(change.Key, out var value) ? value : null,
            StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ConfigurationValidationResult> CheckHealthAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var state = await ReadStateAsync(cancellationToken).ConfigureAwait(false);
            return state.All(pair =>
                    !string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
                ? ConfigurationValidationResult.Success("Sandbox state is readable and structurally healthy.")
                : ConfigurationValidationResult.Failure("Sandbox state contains an empty key or value.");
        }
        catch (JsonException exception)
        {
            return ConfigurationValidationResult.Failure(
                $"Sandbox state is not valid JSON: {exception.Message}");
        }
    }

    public async Task<ConfigurationValidationResult> SmokeTestAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        var readback = await ReadbackAsync(changeSet, cancellationToken).ConfigureAwait(false);
        var allMatch = changeSet.Changes.All(change =>
            readback.TryGetValue(change.Key, out var effective) &&
            string.Equals(change.RequestedValue, effective, StringComparison.Ordinal));
        return allMatch
            ? ConfigurationValidationResult.Success("Sandbox smoke test confirmed effective settings.")
            : ConfigurationValidationResult.Failure("Sandbox smoke test found an effective-value mismatch.");
    }

    public async Task RollbackAsync(
        ConfigurationBackup backup,
        CancellationToken cancellationToken)
    {
        var backupPath = ValidateBackupLocation(backup.Location);
        if (backup.PreviousStateExisted)
        {
            if (!File.Exists(backupPath))
            {
                throw new FileNotFoundException("The transaction backup is missing.", backupPath);
            }

            var payload = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
            var state = JsonSerializer.Deserialize<Dictionary<string, string>>(payload, JsonOptions)
                ?? throw new JsonException("The transaction backup did not contain an object.");
            await WriteStateAtomicallyAsync(
                new Dictionary<string, string>(state, StringComparer.OrdinalIgnoreCase),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (File.Exists(_stateFilePath))
        {
            File.Delete(_stateFilePath);
        }
    }

    /// <summary>
    /// Value rules are keyed case-insensitively so that a differently capitalised setting name,
    /// which the safety policy and the state dictionary both accept, cannot skip validation.
    /// </summary>
    private static readonly Dictionary<string, Func<string, string?>> ValueRules =
        new Dictionary<string, Func<string, string?>>(StringComparer.OrdinalIgnoreCase)
        {
            [ContextTargetKey] = value =>
                int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var context) &&
                context is >= 512 and <= 2_097_152
                    ? null
                    : "Context target must be an integer between 512 and 2097152.",

            [ParallelRequestsKey] = value =>
                int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parallel) &&
                parallel is >= 1 and <= 64
                    ? null
                    : "Parallel request count must be an integer between 1 and 64.",

            [LocalEndpointKey] = value =>
                Uri.TryCreate(value, UriKind.Absolute, out var endpoint) &&
                (endpoint.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                 endpoint.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) &&
                IsLoopbackHost(endpoint.Host)
                    ? null
                    : "Stage 2 local endpoints must use HTTP or HTTPS on localhost or a loopback address.",

            [VisibleGpusKey] = value =>
            {
                var gpuIds = value.Split(
                    ',',
                    StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                return gpuIds.Length > 0 &&
                       gpuIds.All(id => int.TryParse(
                           id,
                           NumberStyles.None,
                           CultureInfo.InvariantCulture,
                           out var index) && index >= 0)
                    ? null
                    : "Visible GPU selection must be a comma-separated list of zero-based GPU indexes.";
            },

            [ModelStoragePathKey] = value =>
                Path.IsPathFullyQualified(value)
                    ? null
                    : "Model storage path must be fully qualified.",

            [KeepAliveKey] = value =>
                value is "0" or "-1" ||
                TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out _)
                    ? null
                    : "Keep-alive must be 0, -1, or an invariant time span such as 00:05:00.",

            [CodexProfileKey] = value =>
                value.Equals("local", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("hosted", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : "Codex profile must be 'local' or 'hosted'.",

            [SelectedModelKey] = value =>
                value.Length <= 256
                    ? null
                    : "Selected model name cannot exceed 256 characters."
        };

    private static string? ValidateSetting(ConfigurationChange change) =>
        ValueRules.TryGetValue(change.Key, out var rule)
            ? rule(change.RequestedValue)
            : $"Setting '{change.Key}' is not supported by the sandbox adapter.";

    private static bool IsLoopbackHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("127.0.0.1", StringComparison.Ordinal) ||
        host.Equals("::1", StringComparison.Ordinal) ||
        host.Equals("[::1]", StringComparison.Ordinal);

    private async Task<Dictionary<string, string>> ReadStateAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_stateFilePath))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        await using var stream = new FileStream(
            _stateFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            65_536,
            useAsync: true);
        var state = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(
            stream,
            JsonOptions,
            cancellationToken).ConfigureAwait(false);
        return state is null
            ? throw new JsonException("Sandbox state did not contain an object.")
            : new Dictionary<string, string>(state, StringComparer.OrdinalIgnoreCase);
    }

    private async Task WriteStateAtomicallyAsync(
        Dictionary<string, string> state,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_rootDirectory);
        var temporaryPath = Path.Combine(_rootDirectory, $".effective-settings-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             65_536,
                             useAsync: true))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    state,
                    JsonOptions,
                    cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporaryPath, _stateFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private string ValidateBackupLocation(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            throw new InvalidOperationException("The transaction backup has no location.");
        }

        var fullPath = Path.GetFullPath(location);
        var backupRoot = Path.GetFullPath(_backupDirectory) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(backupRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The transaction backup is outside the sandbox backup directory.");
        }

        return fullPath;
    }
}
