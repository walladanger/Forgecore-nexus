using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace ForgeCore.Nexus.App.Logging;

internal static class BootstrapLog
{
    private static readonly object Sync = new();
    private static string? _filePath;

    public static string Initialize(string[] args)
    {
        _filePath = AppPaths.SessionLogFilePath;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        Write("BOOT", $"{AppPaths.VersionedName} process entry reached before application loading.");
        Write("BOOT", $"Session={AppPaths.SessionId}; ProcessId={Environment.ProcessId}; ArgsCount={args.Length}.");
        Write("BOOT", $"OS={RuntimeInformation.OSDescription}; OSArchitecture={RuntimeInformation.OSArchitecture}; ProcessArchitecture={RuntimeInformation.ProcessArchitecture}.");
        Write("BOOT", $"Framework={RuntimeInformation.FrameworkDescription}; RuntimeVersion={Environment.Version}; 64BitProcess={Environment.Is64BitProcess}.");
        Write("BOOT", $"Machine={Environment.MachineName}; ProcessorCount={Environment.ProcessorCount}; Interactive={Environment.UserInteractive}.");
        Write("BOOT", $"BaseDirectory={AppContext.BaseDirectory}; CurrentDirectory={Environment.CurrentDirectory}.");
        Write("BOOT", $"DebugRoot={AppPaths.DebugRoot}; DataRoot={AppPaths.DataRoot}.");
        return _filePath;
    }

    public static void Write(string stage, string message) => WriteInternal(stage, message, null);

    public static void WriteException(string stage, Exception exception, string message) =>
        WriteInternal(stage, message, exception);

    public static void Shutdown()
    {
        Write("SHUTDOWN", "Application process is exiting normally.");
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs eventArgs)
    {
        if (eventArgs.ExceptionObject is Exception exception)
        {
            WriteException("FATAL", exception, $"Unhandled AppDomain exception. IsTerminating={eventArgs.IsTerminating}.");
            WriteCrashReport(exception, eventArgs.IsTerminating);
        }
        else
        {
            Write("FATAL", $"Unhandled non-Exception object: {eventArgs.ExceptionObject}. IsTerminating={eventArgs.IsTerminating}.");
        }
    }

    private static void WriteCrashReport(Exception exception, bool isTerminating)
    {
        try
        {
            var path = Path.Combine(AppPaths.CrashRoot, $"{AppPaths.VersionedName}_{AppPaths.SessionId}.crash.txt");
            var report = new StringBuilder()
                .Append("Application: ").AppendLine(AppPaths.VersionedName)
                .Append("Session: ").AppendLine(AppPaths.SessionId)
                .Append("TimeUtc: ").AppendLine(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))
                .Append("IsTerminating: ").AppendLine(isTerminating.ToString(CultureInfo.InvariantCulture))
                .Append("OS: ").AppendLine(RuntimeInformation.OSDescription)
                .Append("Framework: ").AppendLine(RuntimeInformation.FrameworkDescription)
                .AppendLine()
                .Append(exception)
                .ToString();
            File.WriteAllText(path, report, Encoding.UTF8);
        }
        catch
        {
            // Never replace the original crash with a crash-reporting exception.
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        WriteException("TASK", eventArgs.Exception, "Unobserved task exception captured.");
        eventArgs.SetObserved();
    }

    private static void WriteInternal(string stage, string message, Exception? exception)
    {
        var path = _filePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var builder = new StringBuilder()
            .Append(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))
            .Append(" [")
            .Append(stage)
            .Append("] ")
            .Append(message);
        if (exception is not null)
        {
            builder.AppendLine().Append(exception);
        }

        lock (Sync)
        {
            try
            {
                File.AppendAllText(path, builder + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Bootstrap logging must never hide the original startup failure.
            }
        }
    }
}
