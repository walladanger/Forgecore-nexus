namespace ForgeCore.Nexus.App;

public sealed class MetricCardViewModel(
    Guid descriptorId,
    Guid deviceId,
    string key,
    string label,
    string deviceName,
    string unit) : ObservableObject
{
    private double? _value;
    private string _source = "WAITING";
    private IReadOnlyList<double> _history = [];

    public Guid DescriptorId { get; } = descriptorId;
    public Guid DeviceId { get; } = deviceId;
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string DeviceName { get; } = deviceName;
    public string Unit { get; } = unit;
    public string DisplayValue => _value is null ? "--" : $"{_value:0.##} {Unit}";
    public string Source => _source;
    public IReadOnlyList<double> History => _history;

    public void Update(double value, string source)
    {
        SetProperty(ref _value, value, nameof(DisplayValue));
        SetProperty(ref _source, source.ToUpperInvariant(), nameof(Source));
        var history = _history.Count >= 45 ? _history.Skip(_history.Count - 44).ToList() : [.. _history];
        history.Add(value);
        SetProperty(ref _history, history, nameof(History));
    }
}
