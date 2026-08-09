namespace ForgeCore.Nexus.Contracts;

/// <summary>
/// Single source of truth for credential-like configuration keys and values.
/// Stage 2 refuses to persist anything this detector flags because Nexus has no
/// operating-system credential storage yet.
/// </summary>
public static class ConfigurationSecretDetector
{
    private const int MinimumOpaqueSecretLength = 32;
    private const double MinimumOpaqueSecretEntropy = 4.2d;

    private static readonly string[] SensitiveKeyFragments =
    [
        "password",
        "passwd",
        "pwd",
        "passphrase",
        "secret",
        "token",
        "apikey",
        "api-key",
        "api_key",
        "accesskey",
        "access-key",
        "access_key",
        "privatekey",
        "private-key",
        "private_key",
        "credential",
        "authorization",
        "session-id",
        "session_id",
        "cookie",
        "signature",
        "connection-string",
        "connection_string"
    ];

    private static readonly string[] SensitiveValuePrefixes =
    [
        "Bearer ",
        "Basic ",
        "sk-",
        "sk_live_",
        "sk_test_",
        "rk_live_",
        "ghp_",
        "gho_",
        "ghu_",
        "ghs_",
        "ghr_",
        "github_pat_",
        "glpat-",
        "xoxb-",
        "xoxp-",
        "xapp-",
        "hf_",
        "gsk_",
        "AKIA",
        "ASIA",
        "AIza",
        "-----BEGIN "
    ];

    public static bool LooksSensitiveKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) &&
        SensitiveKeyFragments.Any(fragment => key.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    public static bool LooksLikeSecretValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim();
        return SensitiveValuePrefixes.Any(prefix =>
                   candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) ||
               IsJsonWebToken(candidate) ||
               IsOpaqueHighEntropyToken(candidate);
    }

    /// <summary>Matches header.payload.signature tokens whose header is base64url JSON.</summary>
    private static bool IsJsonWebToken(string value)
    {
        var segments = value.Split('.');
        return segments.Length == 3 &&
               segments[0].StartsWith("eyJ", StringComparison.Ordinal) &&
               segments.All(segment => segment.Length > 0 && segment.All(IsTokenCharacter));
    }

    /// <summary>
    /// Flags long opaque tokens such as base64 blobs, hex digests, and random API keys. Values
    /// containing path separators, whitespace, or punctuation outside the token alphabet are
    /// treated as ordinary settings so paths, endpoints, and model names are not rejected.
    /// </summary>
    private static bool IsOpaqueHighEntropyToken(string value)
    {
        if (value.Length < MinimumOpaqueSecretLength)
        {
            return false;
        }

        if (value.All(char.IsAsciiHexDigit))
        {
            return true;
        }

        return value.All(IsTokenCharacter) &&
               value.Any(char.IsAsciiDigit) &&
               value.Any(char.IsAsciiLetterUpper) &&
               value.Any(char.IsAsciiLetterLower) &&
               ShannonEntropyPerCharacter(value) >= MinimumOpaqueSecretEntropy;
    }

    private static bool IsTokenCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '+' or '/' or '=' or '-' or '_';

    private static double ShannonEntropyPerCharacter(string value)
    {
        var counts = new Dictionary<char, int>();
        foreach (var character in value)
        {
            counts[character] = counts.TryGetValue(character, out var count) ? count + 1 : 1;
        }

        var entropy = 0.0d;
        foreach (var count in counts.Values)
        {
            var probability = (double)count / value.Length;
            entropy -= probability * Math.Log2(probability);
        }

        return entropy;
    }
}
