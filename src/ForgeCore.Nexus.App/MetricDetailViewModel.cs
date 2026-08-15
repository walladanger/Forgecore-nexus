using System.ComponentModel;

namespace ForgeCore.Nexus.App;

public sealed class MetricDetailViewModel : ObservableObject, IDisposable
{
    private readonly MetricCardViewModel _card;
    private bool _isPaused;
    private IReadOnlyList<double> _history;
    private IReadOnlyList<DateTimeOffset> _timestamps;

    public MetricDetailViewModel(MetricCardViewModel card)
    {
        _card = card;
        _history = card.History;
        _timestamps = card.Timestamps;
        card.PropertyChanged += OnCardChanged;
    }

    public MetricCardViewModel Card => _card;
    public IReadOnlyList<double> History { get => _history; private set => SetProperty(ref _history, value); }
    public IReadOnlyList<DateTimeOffset> Timestamps { get => _timestamps; private set => SetProperty(ref _timestamps, value); }
    public bool IsPaused { get => _isPaused; private set { if (SetProperty(ref _isPaused, value)) OnPropertyChanged(nameof(PauseLabel)); } }
    public string PauseLabel => IsPaused ? "Resume live updates" : "Pause graph";

    public void TogglePause()
    {
        IsPaused = !IsPaused;
        if (!IsPaused) Refresh();
    }

    private void OnCardChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (!IsPaused && eventArgs.PropertyName is nameof(MetricCardViewModel.History) or nameof(MetricCardViewModel.Timestamps))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        History = _card.History;
        Timestamps = _card.Timestamps;
        OnPropertyChanged(nameof(Card));
    }

    public void Dispose() => _card.PropertyChanged -= OnCardChanged;
}
