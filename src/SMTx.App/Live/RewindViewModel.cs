using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Resources;
using SMTx.App.World;

namespace SMTx.App.Live;

/// <summary>Looks back at the last hour of reports and kills. While it does, it says so, because an old map must never pass for the present one.</summary>
public sealed partial class RewindViewModel : ObservableObject, IDisposable
{
    private readonly Situation _situation;
    private readonly LiveData _live;

    public RewindViewModel(Situation situation, LiveData live)
    {
        (_situation, _live) = (situation, live);
        situation.RewindChanged += Refresh;
    }

    public double Shortest { get; } = -Situation.Furthest.TotalMinutes;

    /// <summary>The bar is there.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>From minus sixty minutes to now, so that later is to the right.</summary>
    public double Position
    {
        get => _situation.Past is { } past ? (past - _live.Now).TotalMinutes : 0;
        set
        {
            // The slider also writes back what it was given while the hour plays.
            if (Math.Abs(value - Position) > 0.02)
            {
                _situation.LookBack(TimeSpan.FromMinutes(-value));
            }
        }
    }

    public bool IsPlaying => _situation.IsPlaying;

    public string PlayText => IsPlaying ? Strings.RewindPause : Strings.RewindPlay;

    public bool IsPast => _situation.Past is not null;

    public string Text => _situation.Past is { } past ? Strings.Format(Strings.RewindShows, WorldText.Eve(past), WorldText.Length(_live.Now - past)) : Strings.RewindNow;

    public void Dispose() => _situation.RewindChanged -= Refresh;

    /// <summary>Opens the bar, or closes it and goes back to now.</summary>
    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
        if (!IsOpen)
        {
            _situation.LookBack(TimeSpan.Zero);
        }
    }

    [RelayCommand]
    private void Play()
    {
        if (IsPlaying)
        {
            _situation.Pause();
        }
        else
        {
            _situation.Play();
        }
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
