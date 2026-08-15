using Avalonia.Controls;

namespace ForgeCore.Nexus.App;

public sealed partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private TelemetryWidgetWindow? _widget;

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
