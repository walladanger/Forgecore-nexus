using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Avalonia.Threading;
using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.App;

public sealed class BenchmarkLabViewModel : ObservableObject, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly BenchmarkRunner _runner;
    private readonly ProcessBenchmarkExecutor _executor;
    private CancellationTokenSource? _runCancellation;
    private BenchmarkFamilyViewModel _selectedFamily;
    private string _selectedScenario;
    private string _toolPath = string.Empty;
    private string _modelPath = string.Empty;
    private string _scriptPath = string.Empty;
    private string _additionalArguments = string.Empty;
    private int _repetitions = 5;
    private int _threads = Math.Max(Environment.ProcessorCount, 1);
    private int _tensorParallelSize = 1;
    private bool _isRunning;
    private string _state = "READY";
    private string _progress = "Select a benchmark, provide its prerequisites, then run it.";
    private string _resultSummary = "No benchmark has been run in this session.";
    private BenchmarkRunResult? _lastResult;

    public BenchmarkLabViewModel(BenchmarkRunner runner, ProcessBenchmarkExecutor executor)
    {
        _runner = runner;
        _executor = executor;
        Families = ForgeCoreBenchmarkPack.Families.Select(BenchmarkFamilyViewModel.FromFamily).ToList();
        _selectedFamily = Families[0];
        _selectedScenario = _selectedFamily.Scenarios[0];
    }

    public IReadOnlyList<BenchmarkFamilyViewModel> Families { get; }
    public ObservableCollection<BenchmarkResultRowViewModel> Results { get; } = [];
    public IReadOnlyList<string> Scenarios => SelectedFamily.Scenarios;

    public BenchmarkFamilyViewModel SelectedFamily
    {
        get => _selectedFamily;
        set
        {
            if (SetProperty(ref _selectedFamily, value))
            {
                SelectedScenario = value.Scenarios[0];
                OnPropertyChanged(nameof(Scenarios));
                OnPropertyChanged(nameof(NeedsModel));
                OnPropertyChanged(nameof(NeedsScript));
                State = "READY";
                Progress = value.SetupSummary;
            }
        }
    }

    public string SelectedScenario
    {
        get => _selectedScenario;
        set => SetProperty(ref _selectedScenario, value);
    }

    public string ToolPath { get => _toolPath; set => SetProperty(ref _toolPath, value); }
    public string ModelPath { get => _modelPath; set => SetProperty(ref _modelPath, value); }
    public string ScriptPath { get => _scriptPath; set => SetProperty(ref _scriptPath, value); }
    public string AdditionalArguments { get => _additionalArguments; set => SetProperty(ref _additionalArguments, value); }
    public int Repetitions { get => _repetitions; set => SetProperty(ref _repetitions, Math.Clamp(value, 1, 20)); }
    public int Threads { get => _threads; set => SetProperty(ref _threads, Math.Clamp(value, 1, 512)); }
    public int TensorParallelSize { get => _tensorParallelSize; set => SetProperty(ref _tensorParallelSize, Math.Clamp(value, 1, 16)); }
    public bool IsRunning { get => _isRunning; private set { if (SetProperty(ref _isRunning, value)) OnPropertyChanged(nameof(IsNotRunning)); } }
    public bool IsNotRunning => !IsRunning;
    public bool NeedsModel => SelectedFamily.Id is "llama-bench" or "vllm" or "openvino-genai";
    public bool NeedsScript => SelectedFamily.Id == "openvino-genai";
    public string State { get => _state; private set => SetProperty(ref _state, value); }
    public string Progress { get => _progress; private set => SetProperty(ref _progress, value); }
    public string ResultSummary { get => _resultSummary; private set => SetProperty(ref _resultSummary, value); }

    public async Task RunAsync()
    {
        if (IsRunning)
        {
            return;
        }

        Results.Clear();
        ResultSummary = "Waiting for results…";
        IsRunning = true;
        State = "PREPARING";
        Progress = "Building the benchmark profile and validating prerequisites.";
        _runCancellation = new CancellationTokenSource();

        try
        {
            var workload = CreateWorkload();
            var tracked = new ProgressWorkload(workload, Repetitions, ReportProgress);
            var result = await _runner.RunAsync(tracked, _runCancellation.Token);
            _lastResult = result;
            await Dispatcher.UIThread.InvokeAsync(() => PresentResult(result));
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                State = "CANCELLED";
                Progress = "The benchmark was stopped safely.";
                ResultSummary = "Cancelled; no result was published.";
            });
        }
        catch (Exception exception)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                State = "FAILED";
                Progress = exception.Message;
                ResultSummary = "Benchmark failed prerequisite or execution validation.";
            });
        }
        finally
        {
            _runCancellation.Dispose();
            _runCancellation = null;
            await Dispatcher.UIThread.InvokeAsync(() => IsRunning = false);
        }
    }

    public void Stop()
    {
        if (_runCancellation is not null)
        {
            State = "STOPPING";
            Progress = "Stopping the active process and preserving completed trial output…";
            _runCancellation.Cancel();
        }
    }

    public async Task<string> ExportAsync(string format, CancellationToken cancellationToken = default)
    {
        if (_lastResult is null)
        {
            throw new InvalidOperationException("Run a benchmark before exporting results.");
        }

        var directory = Directory.CreateDirectory(Path.Combine(AppPaths.ExportRoot, "Benchmarks")).FullName;
        var stem = $"{AppPaths.VersionedName}-Benchmark-{_lastResult.Definition.Id}-{DateTimeOffset.Now:yyyyMMdd-HHmmss}";
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            var jsonPath = Path.Combine(directory, stem + ".json");
            var json = JsonSerializer.Serialize(_lastResult, JsonOptions);
            await File.WriteAllTextAsync(jsonPath, json, cancellationToken);
            return jsonPath;
        }

        var csvPath = Path.Combine(directory, stem + ".csv");
        var csv = new StringBuilder("metric,unit,samples,mean,median,minimum,maximum,stddev,cv_percent,confidence\n");
        foreach (var statistic in _lastResult.Statistics.Values)
        {
            var definition = _lastResult.Definition.Metrics.First(metric => metric.Key == statistic.MetricKey);
            csv.Append(Csv(definition.DisplayName)).Append(',').Append(Csv(definition.Unit)).Append(',')
                .Append(statistic.SampleCount).Append(',').Append(F(statistic.Mean)).Append(',')
                .Append(F(statistic.Median)).Append(',').Append(F(statistic.Minimum)).Append(',')
                .Append(F(statistic.Maximum)).Append(',').Append(F(statistic.StandardDeviation)).Append(',')
                .Append(F(statistic.CoefficientOfVariationPercent)).Append(',').Append(statistic.Confidence).AppendLine();
        }
        await File.WriteAllTextAsync(csvPath, csv.ToString(), cancellationToken);
        return csvPath;
    }

    private IBenchmarkWorkload CreateWorkload()
    {
        var arguments = SplitArguments(AdditionalArguments);
        return SelectedFamily.Id switch
        {
            "llama-bench" => new LlamaBenchWorkload(
                new LlamaBenchOptions(ToolPath, ModelPath, LlamaScenario(SelectedScenario), Threads, AdditionalArguments: arguments),
                _executor),
            "vllm" => Profile(VllmBenchmarkProfiles.Create(new VllmProfileOptions(
                ToolPath, ModelPath, SelectedScenario.Contains("Latency", StringComparison.OrdinalIgnoreCase) ? VllmBenchmarkMode.Latency : VllmBenchmarkMode.Throughput,
                TensorParallelSize, AdditionalArguments: arguments))),
            "openvino-genai" => Profile(OpenVinoGenAiBenchmarkProfile.Create(new OpenVinoGenAiProfileOptions(
                ToolPath, ScriptPath, ModelPath, AdditionalArguments: arguments))),
            "clpeak" => Profile(ClpeakBenchmarkProfile.Create(new ClpeakProfileOptions(
                ToolPath, EnumForScenario<ClpeakScenario>(SelectedScenario), AdditionalArguments: arguments))),
            "cl-mem" => Profile(ClMemBenchmarkProfiles.Create(new ClMemProfileOptions(
                ToolPath, EnumForScenario<ClMemScenario>(SelectedScenario), arguments))),
            "mixbench" => Profile(MixbenchBenchmarkProfile.Create(new MixbenchProfileOptions(
                ToolPath, EnumForScenario<MixbenchBackend>(SelectedScenario), arguments))),
            "stream" => Profile(StreamBenchmarkProfile.Create(new StreamProfileOptions(
                ToolPath, EnumForScenario<StreamScenario>(SelectedScenario), arguments))),
            _ => throw new NotSupportedException($"Benchmark family '{SelectedFamily.Id}' is not supported.")
        };
    }

    private ProfileBenchmarkWorkload Profile(BenchmarkProfile profile) => new(profile, _executor);

    private void ReportProgress(string state, string message) =>
        Dispatcher.UIThread.Post(() => { State = state; Progress = message; });

    private void PresentResult(BenchmarkRunResult result)
    {
        State = result.Status.ToString().ToUpperInvariant();
        Progress = result.Error ?? $"Finished {result.Trials.Count(trial => !trial.IsWarmup)} measured trial(s).";
        foreach (var pair in result.Statistics.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var metric = result.Definition.Metrics.First(item => item.Key == pair.Key);
            Results.Add(new BenchmarkResultRowViewModel(
                metric.DisplayName, metric.Unit, pair.Value.Mean, pair.Value.Median,
                pair.Value.Minimum, pair.Value.Maximum, pair.Value.CoefficientOfVariationPercent,
                pair.Value.SampleCount, pair.Value.Confidence.ToString()));
        }

        ResultSummary = result.Status == BenchmarkRunStatus.Completed
            ? $"{result.Definition.DisplayName} complete · {(result.CompletedAt - result.StartedAt).TotalSeconds:0.0}s · {Results.Count} metric(s)"
            : result.Error ?? result.Status.ToString();
    }

    private static T EnumForScenario<T>(string scenario) where T : struct, Enum
    {
        var normalized = scenario.Replace("-", string.Empty).Replace(" ", string.Empty);
        return Enum.TryParse<T>(normalized, true, out var parsed) ? parsed : Enum.GetValues<T>()[0];
    }

    private static LlamaBenchScenario LlamaScenario(string scenario) => scenario switch
    {
        "Prompt 512" => LlamaBenchScenario.PromptProcessing512,
        "Prompt 1024" => LlamaBenchScenario.PromptProcessing1024,
        "Prompt 2048" => LlamaBenchScenario.PromptProcessing2048,
        _ => LlamaBenchScenario.TextGeneration128
    };

    private static string[] SplitArguments(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
    private static string F(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    public void Dispose() => _runCancellation?.Cancel();

    private sealed class ProgressWorkload(
        IBenchmarkWorkload inner,
        int repetitions,
        Action<string, string> report) : IBenchmarkWorkload
    {
        public BenchmarkDefinition Definition { get; } = inner.Definition with
        {
            MinimumMeasuredTrials = repetitions,
            MaximumMeasuredTrials = repetitions
        };

        public async Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken)
        {
            report("PREPARING", "Checking the executable, model, script, and selected configuration.");
            return await inner.ValidateAsync(cancellationToken);
        }

        public Task<BenchmarkTrialResult> ExecuteTrialAsync(Guid runId, int trialNumber, bool isWarmup, CancellationToken cancellationToken)
        {
            report(isWarmup ? "WARMUP" : $"RUN {trialNumber}/{repetitions}",
                isWarmup ? "Warming caches and the selected runtime." : $"Measured trial {trialNumber} of {repetitions} is running.");
            return inner.ExecuteTrialAsync(runId, trialNumber, isWarmup, cancellationToken);
        }
    }
}

public sealed record BenchmarkResultRowViewModel(
    string Metric, string Unit, double Mean, double Median, double Minimum,
    double Maximum, double VariancePercent, int Samples, string Confidence)
{
    public string MeanDisplay => $"{Mean:0.###} {Unit}";
    public string RangeDisplay => $"{Minimum:0.###}–{Maximum:0.###} {Unit}";
    public string VarianceDisplay => $"{VariancePercent:0.##}%";
}
