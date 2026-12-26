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

    public async Task<string?> OpenFileAsync(string title, int most)
    {
        if (Window?.StorageProvider is not { CanOpen: true } storage || await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = [FilePickerFileTypes.Json, FilePickerFileTypes.All] }) is not [var file, ..])
        {
            return null;
        }

        using (file)
        {
            await using var stream = await file.OpenReadAsync();
            using var kept = new MemoryStream();
            byte[] part = new byte[81920];
            for (int read; (read = await stream.ReadAsync(part)) > 0;)
            {
                // Not every file says beforehand how big it is.
                kept.Write(part, 0, read);
                if (kept.Length > most)
                {
                    throw new IOException(Resources.Strings.FileTooBig);
                }
            }

            kept.Position = 0;
            using var reader = new StreamReader(kept);
            return await reader.ReadToEndAsync();
        }
    }

    public async Task<bool> SaveFileAsync(string title, string name, string text)
    {
        if (Window?.StorageProvider is not { CanSave: true } storage || await storage.SaveFilePickerAsync(new FilePickerSaveOptions { Title = title, SuggestedFileName = name, FileTypeChoices = [FilePickerFileTypes.Json] }) is not { } file)
        {
            return false;
        }

        using (file)
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(text);
            return true;
        }
    }

    public async Task<bool> OpenFolderAsync(string folder) => Window is { } window && await window.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));

    public async Task<bool> OpenAsync(Uri page) => Window is { } window && await window.Launcher.LaunchUriAsync(page);
}
