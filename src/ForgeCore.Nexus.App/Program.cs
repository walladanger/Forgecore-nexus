using Avalonia;
using ForgeCore.Nexus.Agent.Codex;
using ForgeCore.Nexus.Benchmarks;
using ForgeCore.Nexus.Configuration;
using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Core;
using ForgeCore.Nexus.Gpu.Nvidia;
using ForgeCore.Nexus.Infrastructure;
using ForgeCore.Nexus.Platform.Windows;
using ForgeCore.Nexus.Runtime.Ollama;
using ForgeCore.Nexus.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ForgeCore.Nexus.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        App.Services = ConfigureServices();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddConsole());
        services.AddSingleton(_ => CreateTelemetryProvider());
        services.AddSingleton<ITelemetryProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<IHardwareInventoryProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<ITelemetryCatalogProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<TelemetrySamplingService>();
        services.AddSingleton(_ => new SqliteTelemetryRepository(
            Path.Combine(AppContext.BaseDirectory, "data", NexusConstants.DatabaseFileName)));
        services.AddSingleton(_ => new SqliteConfigurationRepository(
            Path.Combine(AppContext.BaseDirectory, "data", NexusConstants.DatabaseFileName)));
        services.AddSingleton<IConfigurationAuditStore>(
            provider => provider.GetRequiredService<SqliteConfigurationRepository>());
        services.AddSingleton<IConfigurationProfileStore>(
            provider => provider.GetRequiredService<SqliteConfigurationRepository>());
        services.AddSingleton<IConfigurationAdapter>(_ => new SandboxConfigurationAdapter(
            Path.Combine(AppContext.BaseDirectory, "data", "configuration-sandbox")));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IConfigurationTransactionHandler, SafeConfigurationTransactionHandler>();
        services.AddSingleton<BenchmarkRunner>();
        services.AddSingleton<ProcessBenchmarkExecutor>();
        services.AddSingleton<TelemetryCsvExporter>();
        services.AddSingleton<OllamaDiscoveryProvider>();
        services.AddSingleton<IRuntimeDiscoveryProvider>(provider => provider.GetRequiredService<OllamaDiscoveryProvider>());
        services.AddSingleton<CodexDiscoveryProvider>();
        services.AddSingleton<IAgentDiscoveryProvider>(provider => provider.GetRequiredService<CodexDiscoveryProvider>());
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider();
    }

    private static ResilientTelemetryProvider CreateTelemetryProvider()
    {
        var providers = new List<object>();
        if (OperatingSystem.IsWindows())
        {
            providers.Add(new WindowsSystemTelemetryProvider());
            providers.Add(new NvidiaSmiTelemetryProvider());
        }
        else
        {
            providers.Add(new MockTelemetryProvider());
        }

        return new ResilientTelemetryProvider(
            [.. providers.OfType<ITelemetryProvider>()],
            [.. providers.OfType<IHardwareInventoryProvider>()],
            [.. providers.OfType<ITelemetryCatalogProvider>()]);
    }
}
