using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Sources;

namespace SMTx.App.Live;

/// <summary>Always in view, so that a quiet map is never mistaken for a broken one.</summary>
public sealed class SourcesViewModel : ObservableObject, IDisposable
{
    private readonly LiveData _live;

    public SourcesViewModel(LiveData live)
    {
        _live = live;
        live.StatusChanged += OnStatusChanged;
    }

    /// <summary>In words, with a shape for each state, because colour alone is not enough.</summary>
    public string Text => TextOf(_live.Status);

    public string? Hint => _live.Status.Problem ?? _live.Folder;

    public string Icon => _live.Status.State switch
    {
        SourceState.Live => Icons.SourceLive,
        SourceState.Stale => Icons.SourceStale,
        SourceState.Unavailable => Icons.SourceUnavailable,
        _ => Icons.SourceOff,
    };

    public SKColor Colour => _live.Status.State switch
    {
        SourceState.Live => new(0xFF4CC76A),
        SourceState.Stale => new(0xFFFFA62B),
        SourceState.Unavailable => new(0xFFFF4B4B),
        _ => new(0xFF909AA6),
    };

    public static string TextOf(SourceStatus status) => status.State switch
    {
        SourceState.Live => Strings.LogsLive,
        SourceState.Stale => Strings.LogsStale,
        SourceState.Unavailable => Strings.LogsUnavailable,
        _ => Strings.LogsOff,
    };

    public void Dispose() => _live.StatusChanged -= OnStatusChanged;

    private void OnStatusChanged() => OnPropertyChanged(string.Empty);
}
