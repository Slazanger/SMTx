namespace SMTx.Eve.ClientLogs;

/// <summary>Log files that nobody needs any more.</summary>
/// <param name="Before">All of them were last written before this.</param>
/// <param name="Bytes">Their size together.</param>
public sealed record OldLogs(string Folder, DateTimeOffset Before, IReadOnlyList<string> Files, long Bytes)
{
    /// <summary>EVE restarts every day, so a file this old is not in use.</summary>
    public static readonly TimeSpan YoungestAge = TimeSpan.FromDays(1);

    /// <summary>Finds logs that were not written to for some time. Files with names that EVE does not use are left out, and so is everything in other folders.</summary>
    public static OldLogs Find(string folder, TimeSpan age, DateTimeOffset now)
    {
        var before = now - (age > YoungestAge ? age : YoungestAge);
        var files = new List<string>();
        long bytes = 0;
        foreach (string kind in new[] { "Chatlogs", "Gamelogs" })
        {
            if (LogFolders.Resolve(folder, kind) is { } path)
            {
                foreach (var file in new DirectoryInfo(path).EnumerateFiles("*.txt"))
                {
                    if (IsOld(file, before))
                    {
                        files.Add(file.FullName);
                        bytes += file.Length;
                    }
                }
            }
        }

        return new OldLogs(folder, before, files, bytes);
    }

    /// <summary>Deletes the files for good. A file that was written to since they were found is kept.</summary>
    /// <returns>How many were deleted, and why the first of the others was not.</returns>
    public (int Deleted, string? Problem) Delete(CancellationToken cancel)
    {
        int deleted = 0;
        string? problem = null;
        foreach (string path in Files)
        {
            cancel.ThrowIfCancellationRequested();
            var file = new FileInfo(path);
            if (!file.Exists || !IsOld(file, Before))
            {
                continue;
            }

            try
            {
                file.Delete();
                deleted++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                problem ??= error.Message;
            }
        }

        return (deleted, problem);
    }

    private static bool IsOld(FileInfo file, DateTimeOffset before) =>
        LogFileName.Parse(file.Name) is { } name && name.Started < before && file.LastWriteTimeUtc < before.UtcDateTime && file.LinkTarget is null;
}
