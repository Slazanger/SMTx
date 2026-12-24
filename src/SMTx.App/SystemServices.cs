using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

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

    public async Task<string?> ReadClipboardAsync()
    {
        if (Window?.Clipboard is not { } clipboard)
        {
            return null;
        }

        try
        {
            return await clipboard.TryGetTextAsync();
        }
        catch (Exception error) when (error is ExternalException or TimeoutException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceWarning($"The clipboard cannot be read: {error.Message}");
            return null;
        }
    }

    public async Task<string?> PickFolderAsync(string title, string? start)
    {
        if (Window?.StorageProvider is not { CanPickFolder: true } storage)
        {
            return null;
        }

        var from = start is null ? null : await storage.TryGetFolderFromPathAsync(start);
        var picked = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, SuggestedStartLocation = from });
        return picked is [var folder, ..] ? folder.TryGetLocalPath() : null;
    }

    public async Task<bool> OpenAsync(Uri page) => Window is { } window && await window.Launcher.LaunchUriAsync(page);
}
