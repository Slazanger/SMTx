using SMTx.App.Settings;

namespace SMTx.App.Tests;

public sealed class SafeFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Writes_the_whole_file_or_leaves_the_old_one()
    {
        string path = Path.Combine(_folder, "deeper", "file.json");
        SafeFile.Write(path, file => file.Write("old"u8));
        Assert.Equal("old", File.ReadAllText(path));

        Assert.Throws<InvalidOperationException>(() => SafeFile.Write(path, file =>
        {
            file.Write("ne"u8);
            throw new InvalidOperationException();
        }));
        Assert.Equal("old", File.ReadAllText(path));

        SafeFile.Write(path, file => file.Write("new"u8));
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }
}
