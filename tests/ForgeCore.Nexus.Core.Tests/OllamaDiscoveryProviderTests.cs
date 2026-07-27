using System.Net;
using System.Text;
using ForgeCore.Nexus.Runtime.Ollama;
using Xunit;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class OllamaDiscoveryProviderTests
{
    [Fact]
    public async Task Discovery_reads_version_and_active_models_without_writes()
    {
        using var client = new HttpClient(new FakeOllamaHandler());
        var provider = new OllamaDiscoveryProvider(client, new Uri("http://127.0.0.1:11434/"));

        var result = await provider.DiscoverAsync(CancellationToken.None);

        Assert.True(result.IsApiAvailable);
        Assert.Equal("0.9.1", result.Version);
        Assert.Equal(["qwen3:14b"], result.ActiveModels);
    }

    private sealed class FakeOllamaHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var json = request.RequestUri?.AbsolutePath switch
            {
                "/api/version" => """{"version":"0.9.1"}""",
                "/api/ps" => """{"models":[{"name":"qwen3:14b"}]}""",
                _ => "{}"
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
