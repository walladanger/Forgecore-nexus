using Avalonia.Controls;

namespace ForgeCore.Nexus.App;

public sealed partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private TelemetryWidgetWindow? _widget;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Opened += OnOpened;
    }

    private async void OnOpened(object? sender, EventArgs e) => await _viewModel.StartAsync();

    private async void OnExportClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        await _viewModel.ExportCsvAsync();

    private void OnWidgetClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_widget is null)
        {
            _widget = new TelemetryWidgetWindow { DataContext = _viewModel };
            _widget.Closed += (_, _) => _widget = null;
            _widget.Show();
        }

        _widget.Activate();
    }
}
