namespace ForgeCore.Nexus.Configuration;

using ForgeCore.Nexus.Contracts;

public static class ConfigurationSafetyPolicy
{
    public static readonly IReadOnlySet<string> EarlyPhaseBlockedCategories =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gpu-voltage",
            "gpu-clock",
            "fan-curve",
            "bios",
            "firmware",
            "driver",
            "cpu-voltage",
            "memory-timing",
            "os-security"
        };

    private static readonly string[] SensitiveKeyFragments =
    [
        "password",
        "secret",
        "token",
        "api-key",
        "api_key",
        "private-key",
        "private_key",
        "credential"
    ];

    private static readonly string[] SensitiveValuePrefixes =
    [
        "Bearer ",
        "sk-",
        "ghp_",
        "github_pat_",
        "-----BEGIN PRIVATE KEY-----"
    ];

    public static ConfigurationSafetyValidation Validate(
        ConfigurationChangeSet changeSet,
        IConfigurationAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(changeSet);
        ArgumentNullException.ThrowIfNull(adapter);

        if (changeSet.Id == Guid.Empty)
        {
            return ConfigurationSafetyValidation.Reject(
                ConfigurationChangeState.Failed,
                "A configuration transaction requires a non-empty identifier.");
        }

        if (changeSet.Changes.Count == 0)
        {
            return ConfigurationSafetyValidation.Reject(
                ConfigurationChangeState.Failed,
                "A configuration transaction requires at least one change.");
        }

        var duplicate = changeSet.Changes
            .GroupBy(change => change.Key, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            return ConfigurationSafetyValidation.Reject(
                ConfigurationChangeState.Failed,
                $"Setting '{duplicate.Key}' appears more than once.");
        }

        var duplicateCapability = adapter.Capabilities
            .GroupBy(capability => capability.Key, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateCapability is not null)
        {
            return ConfigurationSafetyValidation.Reject(
                ConfigurationChangeState.Failed,
                $"Adapter '{adapter.Id}' declares setting '{duplicateCapability.Key}' more than once.");
        }

        var capabilities = adapter.Capabilities.ToDictionary(
            capability => capability.Key,
            StringComparer.OrdinalIgnoreCase);

        foreach (var change in changeSet.Changes)
        {
            if (string.IsNullOrWhiteSpace(change.Key) || string.IsNullOrWhiteSpace(change.RequestedValue))
            {
                return ConfigurationSafetyValidation.Reject(
                    ConfigurationChangeState.Failed,
                    "Setting keys and requested values cannot be empty.");
            }

            if (change.RequestedValue.Length > 4_096)
            {
                return ConfigurationSafetyValidation.Reject(
                    ConfigurationChangeState.Failed,
                    $"Setting '{change.Key}' exceeds the maximum supported value length.");
            }

            if (!capabilities.TryGetValue(change.Key, out var capability))
            {
                return ConfigurationSafetyValidation.Reject(
                    ConfigurationChangeState.Unsupported,
                    $"Adapter '{adapter.Id}' does not support setting '{change.Key}'.");
            }

            if (capability.IsSensitive ||
                LooksSensitive(change.Key) ||
                LooksLikeSecretValue(change.RequestedValue))
            {
                return ConfigurationSafetyValidation.Reject(
                    ConfigurationChangeState.Unsupported,
                    $"Setting '{change.Key}' appears to contain a credential or secret and cannot be stored by Stage 2.");
            }

            if (EarlyPhaseBlockedCategories.Contains(capability.Category))
            {
                return ConfigurationSafetyValidation.Reject(
                    ConfigurationChangeState.Unsupported,
                    $"Setting '{change.Key}' belongs to blocked category '{capability.Category}'.");
            }
        }

        return ConfigurationSafetyValidation.Allow();
    }

    public static bool LooksSensitive(string key) =>
        SensitiveKeyFragments.Any(fragment =>
            key.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    public static bool LooksLikeSecretValue(string value) =>
        SensitiveValuePrefixes.Any(prefix =>
            value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}

public sealed record ConfigurationSafetyValidation(
    bool IsAllowed,
    ConfigurationChangeState RejectedState,
    string Message)
{
    public static ConfigurationSafetyValidation Allow() =>
        new(true, ConfigurationChangeState.Requested, "Safety validation passed.");

    public static ConfigurationSafetyValidation Reject(
        ConfigurationChangeState state,
        string message) =>
        new(false, state, message);
}
