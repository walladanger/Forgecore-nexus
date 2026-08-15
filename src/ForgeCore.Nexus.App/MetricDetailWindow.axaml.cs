using Avalonia.Controls;

namespace ForgeCore.Nexus.App;

public sealed partial class MetricDetailWindow : Window, IDisposable
{
    private readonly MainViewModel? _mainViewModel;
    private readonly MetricDetailViewModel? _detailViewModel;

    public MetricDetailWindow() => InitializeComponent();

    public MetricDetailWindow(MainViewModel mainViewModel, MetricCardViewModel card) : this()
    {
        _mainViewModel = mainViewModel;
        _detailViewModel = new MetricDetailViewModel(card);
        DataContext = _detailViewModel;
        Title = $"ForgeCore Nexus 0.5.1 · {card.Label} · {card.DeviceName}";
        Closed += (_, _) => _detailViewModel.Dispose();
    }

    private void OnPauseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _detailViewModel?.TogglePause();
    private async void OnExportCsvClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_mainViewModel is not null && _detailViewModel is not null) await _mainViewModel.ExportMetricAsync(_detailViewModel.Card, "csv");
    }
    private async void OnExportJsonClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_mainViewModel is not null && _detailViewModel is not null) await _mainViewModel.ExportMetricAsync(_detailViewModel.Card, "json");
    }

    public void Dispose() => _detailViewModel?.Dispose();
}
