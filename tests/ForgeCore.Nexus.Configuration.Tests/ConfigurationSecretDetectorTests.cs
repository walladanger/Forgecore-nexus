using ForgeCore.Nexus.Contracts;
using Xunit;

namespace ForgeCore.Nexus.Configuration.Tests;

public sealed class ConfigurationSecretDetectorTests
{
    [Theory]
    [InlineData("runtime.api-token")]
    [InlineData("Runtime.API_KEY")]
    [InlineData("agent.service-credential")]
    [InlineData("runtime.session-id")]
    [InlineData("runtime.authorization")]
    public void Credential_like_keys_are_detected(string key) =>
        Assert.True(ConfigurationSecretDetector.LooksSensitiveKey(key));

    [Theory]
    [InlineData("runtime.selected-model")]
    [InlineData("runtime.model-storage-path")]
    [InlineData("agent.codex-profile")]
    public void Ordinary_keys_are_not_detected(string key) =>
        Assert.False(ConfigurationSecretDetector.LooksSensitiveKey(key));

    [Theory]
    [InlineData("github_pat_not-a-real-token")]
    [InlineData("Bearer not-a-real-token")]
    [InlineData("AKIAIOSFODNN7EXAMPLE")]
    [InlineData("-----BEGIN OPENSSH PRIVATE KEY-----")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.dBjftJeZ4CVPmB92K27uhbUJU1p1r_wW1gFWFOEjXk")]
    [InlineData("Zm9yZ2Vjb3JlLW5leHVzLXNlY3JldC12YWx1ZS0xMjM0NTY3ODkw")]
    [InlineData("9f8b1c2d3e4a5b6c7d8e9f0a1b2c3d4e")]
    public void Credential_like_values_are_detected(string value) =>
        Assert.True(ConfigurationSecretDetector.LooksLikeSecretValue(value));

    [Theory]
    [InlineData("http://127.0.0.1:11434")]
    [InlineData("D:/forgecore/models")]
    [InlineData("/var/lib/forgecore/models/local-store")]
    [InlineData("llama3.1:70b-instruct-q4_K_M")]
    [InlineData("00:05:00")]
    [InlineData("0,1,2")]
    [InlineData("hosted")]
    public void Ordinary_values_are_not_detected(string value) =>
        Assert.False(ConfigurationSecretDetector.LooksLikeSecretValue(value));
}
