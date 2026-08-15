using Avalonia;
using ForgeCore.Nexus.Agent.Codex;
using ForgeCore.Nexus.App.Diagnostics;
using ForgeCore.Nexus.App.Logging;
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
    private static readonly Action<ILogger, string, string, string, Exception?> LogServicesConfigured =
        LoggerMessage.Define<string, string, string>(
            LogLevel.Information,
            new EventId(10, nameof(LogServicesConfigured)),
            "{Application} services configured. LogPath={LogPath}; DataPath={DataPath}.");

    private static readonly Action<ILogger, Exception?> LogLifetimeReturned =
        LoggerMessage.Define(
            LogLevel.Information,
            new EventId(11, nameof(LogLifetimeReturned)),
            "Avalonia desktop lifetime returned normally.");

    [STAThread]
    public static void Main(string[] args)
    {
        ServiceProvider? services = null;
        var logPath = BootstrapLog.Initialize(args);
        try
        {
            BootstrapLog.Write("STARTUP", "Configuring dependency injection and persistent application logging.");
            services = ConfigureServices(logPath);
            App.Services = services;

            var startupLogger = services.GetRequiredService<ILoggerFactory>().CreateLogger("ForgeCore.Nexus.App.Startup");
            LogServicesConfigured(
                startupLogger,
                AppPaths.VersionedName,
                logPath,
                AppPaths.DataRoot,
                null);
            BootstrapLog.Write("STARTUP", "Building Avalonia application and entering desktop lifetime.");

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            LogLifetimeReturned(startupLogger, null);
        }
        catch (Exception exception)
        {
            BootstrapLog.WriteException("FATAL", exception, "Application startup or desktop lifetime failed.");
            throw;
        }
        finally
        {
            services?.Dispose();
            BootstrapLog.Shutdown();
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static ServiceProvider ConfigureServices(string logPath)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Trace);
            builder.AddConsole();
            builder.AddProvider(new FileLoggerProvider(logPath));
        });
        services.AddSingleton(_ => CreateTelemetryProvider());
        services.AddSingleton<ITelemetryProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<IHardwareInventoryProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<ITelemetryCatalogProvider>(provider => provider.GetRequiredService<ResilientTelemetryProvider>());
        services.AddSingleton<TelemetrySamplingService>();
        services.AddSingleton(_ => new SqliteTelemetryRepository(
            Path.Combine(AppPaths.DataRoot, NexusConstants.DatabaseFileName)));
        services.AddSingleton(_ => new SqliteConfigurationRepository(
            Path.Combine(AppPaths.DataRoot, NexusConstants.DatabaseFileName)));
        services.AddSingleton<IConfigurationAuditStore>(
            provider => provider.GetRequiredService<SqliteConfigurationRepository>());
        services.AddSingleton<IConfigurationProfileStore>(
            provider => provider.GetRequiredService<SqliteConfigurationRepository>());
        services.AddSingleton<IConfigurationAdapter>(_ => new SandboxConfigurationAdapter(
            Path.Combine(AppPaths.DataRoot, "configuration-sandbox")));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IConfigurationTransactionHandler, SafeConfigurationTransactionHandler>();
        services.AddSingleton<BenchmarkRunner>();
        services.AddSingleton<ProcessBenchmarkExecutor>();
        services.AddSingleton<TelemetryCsvExporter>();
        services.AddSingleton<DiagnosticBundleExporter>();
        services.AddSingleton<OllamaDiscoveryProvider>();
        services.AddSingleton<IRuntimeDiscoveryProvider>(provider => provider.GetRequiredService<OllamaDiscoveryProvider>());
        services.AddSingleton<CodexDiscoveryProvider>();
        services.AddSingleton<IAgentDiscoveryProvider>(provider => provider.GetRequiredService<CodexDiscoveryProvider>());
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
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
