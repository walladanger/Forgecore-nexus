using Avalonia.Media;

namespace ForgeCore.Nexus.App;

public sealed class MetricCardViewModel(
    Guid descriptorId,
    Guid deviceId,
    string key,
    string label,
    string deviceName,
    string unit,
    string category,
    string accent,
    string plainEnglish,
    string whyItMatters,
    IReadOnlyList<HardwarePropertyViewModel> deviceProperties) : ObservableObject
{
    private double? _value;
    private string _source = "WAITING";
    private IReadOnlyList<double> _history = [];
    private IReadOnlyList<DateTimeOffset> _timestamps = [];

    public Guid DescriptorId { get; } = descriptorId;
    public Guid DeviceId { get; } = deviceId;
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string DeviceName { get; } = deviceName;
    public string Unit { get; } = unit;
    public string Category { get; } = category;
    public string Accent { get; } = accent;
    public IBrush AccentBrush { get; } = Brush.Parse(accent);
    public string PlainEnglish { get; } = plainEnglish;
    public string WhyItMatters { get; } = whyItMatters;
    public IReadOnlyList<HardwarePropertyViewModel> DeviceProperties { get; } = deviceProperties;
    public string DisplayValue => _value is null ? "--" : $"{_value:0.##} {Unit}";
    public string Source => _source;
    public IReadOnlyList<double> History => _history;
    public IReadOnlyList<DateTimeOffset> Timestamps => _timestamps;
    public string DetailTitle => Label.ToUpperInvariant();
    public string DetailSummary => $"{PlainEnglish} {WhyItMatters}";

    public void Update(double value, DateTimeOffset timestamp, string source)
    {
        SetProperty(ref _value, value, nameof(DisplayValue));
        SetProperty(ref _source, source.ToUpperInvariant(), nameof(Source));
        var history = _history.Count >= 45 ? _history.Skip(_history.Count - 44).ToList() : [.. _history];
        var timestamps = _timestamps.Count >= 45 ? _timestamps.Skip(_timestamps.Count - 44).ToList() : [.. _timestamps];
        history.Add(value);
        timestamps.Add(timestamp);
        SetProperty(ref _history, history, nameof(History));
        SetProperty(ref _timestamps, timestamps, nameof(Timestamps));
    }
}
