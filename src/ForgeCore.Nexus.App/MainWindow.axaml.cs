using Avalonia.Controls;

namespace ForgeCore.Nexus.App;

public sealed partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private TelemetryWidgetWindow? _widget;
    private readonly List<MetricDetailWindow> _metricWindows = [];

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(MainViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        Opened += OnOpened;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            await _viewModel.StartAsync();
        }
    }

    private async void OnExportClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            await _viewModel.ExportCsvAsync();
        }
    }

    private async void OnExportDiagnosticsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            await _viewModel.ExportDiagnosticBundleAsync();
        }
    }

    private void OnMetricCardClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: MetricCardViewModel card })
        {
            _viewModel.SelectCard(card);
        }
    }

    private void OnCloseDetailsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        _viewModel?.CloseCardDetails();

    private void OnPopoutMetricClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: MetricCardViewModel card }) OpenMetricWindow(card);
    }

    private void OnPopoutSelectedMetricClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel?.SelectedCard is { } card) OpenMetricWindow(card);
    }

    private void OpenMetricWindow(MetricCardViewModel card)
    {
        if (_viewModel is null) return;
        var window = new MetricDetailWindow(_viewModel, card);
        _metricWindows.Add(window);
        window.Closed += (_, _) => _metricWindows.Remove(window);
        window.Show();
    }

    private void OnMoveGroupEarlierClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: MetricGroupViewModel group }) _viewModel.MoveGroup(group, -1);
    }
    private void OnMoveGroupLaterClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: MetricGroupViewModel group }) _viewModel.MoveGroup(group, 1);
    }
    private void OnHideGroupClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: MetricGroupViewModel group }) _viewModel.HideGroup(group);
    }
    private void OnRestoreDashboardClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.RestoreDashboard();
    private void OnOneColumnClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardColumns(1);
    private void OnTwoColumnsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardColumns(2);
    private void OnThreeColumnsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardColumns(3);
    private void OnCompactDensityClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardDensity("Compact");
    private void OnComfortableDensityClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardDensity("Comfortable");
    private void OnExpandedDensityClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.SetDashboardDensity("Expanded");

    private async void OnRunBenchmarkClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null) await _viewModel.BenchmarkLab.RunAsync();
    }
    private void OnStopBenchmarkClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _viewModel?.BenchmarkLab.Stop();
    private async void OnExportBenchmarkCsvClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null) await _viewModel.ExportBenchmarkAsync("csv");
    }
    private async void OnExportBenchmarkJsonClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null) await _viewModel.ExportBenchmarkAsync("json");
    }

    private async void OnRefreshRuntimesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null) await _viewModel.RuntimeControl.RefreshAsync();
    }
    private async void OnStartRuntimeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: RuntimeEntryViewModel runtime }) await _viewModel.RuntimeControl.StartAsync(runtime);
    }
    private async void OnStopRuntimeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: RuntimeEntryViewModel runtime }) await _viewModel.RuntimeControl.StopAsync(runtime);
    }
    private async void OnRestartRuntimeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is not null && sender is Button { DataContext: RuntimeEntryViewModel runtime }) await _viewModel.RuntimeControl.RestartAsync(runtime);
    }

    private void OnWidgetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (_widget is null)
        {
            _widget = new TelemetryWidgetWindow { DataContext = _viewModel };
            _widget.Closed += (_, _) => _widget = null;
            _widget.Show();
        }

        _widget.Activate();
    }
}
