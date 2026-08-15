using Avalonia.Media;

namespace ForgeCore.Nexus.App;

public sealed class MetricGroupViewModel(
    Guid descriptorId,
    string key,
    string label,
    string unit,
    string category,
    string accent,
    string plainEnglish) : ObservableObject
{
    private IReadOnlyList<MetricCardViewModel> _cards = [];
    private IReadOnlyList<IReadOnlyList<double>> _series = [];
    private IReadOnlyList<DateTimeOffset> _timestamps = [];
    private IReadOnlyList<string> _seriesColors = [];
    private string _currentValues = "Waiting for samples";

    public Guid DescriptorId { get; } = descriptorId;
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string Unit { get; } = unit;
    public string Category { get; } = category;
    public string Accent { get; } = accent;
    public IBrush AccentBrush { get; } = Brush.Parse(accent);
    public string PlainEnglish { get; } = plainEnglish;
    public string Title => $"{Label} by device";
    public IReadOnlyList<MetricCardViewModel> Cards => _cards;
    public IReadOnlyList<IReadOnlyList<double>> Series => _series;
    public IReadOnlyList<DateTimeOffset> Timestamps => _timestamps;
    public IReadOnlyList<string> SeriesColors => _seriesColors;
    public string CurrentValues => _currentValues;
    public bool HasMultipleDevices => _cards.Count > 1;

    public void Refresh(IReadOnlyList<MetricCardViewModel> cards)
    {
        SetProperty(ref _cards, cards, nameof(Cards));
        SetProperty(ref _series, cards.Select(card => card.History).ToList(), nameof(Series));
        SetProperty(ref _timestamps, cards.OrderByDescending(card => card.Timestamps.Count).FirstOrDefault()?.Timestamps ?? [], nameof(Timestamps));
        SetProperty(ref _seriesColors, cards.Select((_, index) => ColorFor(index)).ToList(), nameof(SeriesColors));
        SetProperty(
            ref _currentValues,
            string.Join("  |  ", cards.Select(card => $"{ShortDeviceName(card.DeviceName)} {card.DisplayValue}")),
            nameof(CurrentValues));
        OnPropertyChanged(nameof(HasMultipleDevices));
    }

    private string ColorFor(int index)
    {
        var colors = new[] { Accent, "#FCA5A5", "#A78BFA", "#FCD34D", "#93C5FD", "#6EE7B7" };
        return colors[index % colors.Length];
    }

    private static string ShortDeviceName(string deviceName)
    {
        const int maximumLength = 28;
        return deviceName.Length <= maximumLength ? deviceName : deviceName[..maximumLength] + "...";
    }
}
