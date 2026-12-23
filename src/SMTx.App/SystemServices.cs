using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace SMTx.App;

/// <summary>Copies and opens pages through Avalonia, which works on every platform.</summary>
public sealed class SystemServices : ISystemServices
{
    /// <summary>The window to act for. Set once it exists.</summary>
    public TopLevel? Window { get; set; }

    public async Task<bool> CopyAsync(string text)
    {
        if (Window?.Clipboard is not { } clipboard)
        {
            return false;
        }

        try
        {
            await clipboard.SetTextAsync(text);
            return true;
        }
        catch (Exception error) when (error is ExternalException or TimeoutException or InvalidOperationException)
        {
            return false;
        }
    }

    public async Task<bool> OpenAsync(Uri page) => Window is { } window && await window.Launcher.LaunchUriAsync(page);
}
