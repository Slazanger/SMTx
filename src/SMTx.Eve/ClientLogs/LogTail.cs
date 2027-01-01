using System.Text;

namespace SMTx.Eve.ClientLogs;

/// <summary>
/// Reads new text from a file that EVE keeps open and appends to. The file's length is read through an open handle: on Windows,
/// folder listings and <see cref="FileSystemWatcher"/> do not notice new text until EVE closes the file.
/// </summary>
internal sealed class LogTail(string path) : IDisposable
{
    private const int BlockSize = 16 * 1024;

    // No buffer: it would remember the old end of the file.
    private readonly FileStream _stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
    private readonly StringBuilder _partial = new();
    private Decoder? _decoder;

    public string Path { get; } = path;

    /// <summary>Adds the new lines that are complete. A line that is still being written is left for the next time.</summary>
    /// <returns>True if the file has grown.</returns>
    public bool ReadNewLines(List<string> lines)
    {
        if (_stream.Length < _stream.Position)
        {
            // The file was emptied or replaced. EVE does not do that, but a player with an editor can.
            _stream.Position = 0;
            _partial.Clear();
            _decoder = null;
        }

        if (_stream.Length == _stream.Position || (_decoder is null && !FindEncoding()))
        {
            return false;
        }

        byte[] bytes = new byte[BlockSize];
        char[] chars = new char[BlockSize + 2];
        for (int read; (read = _stream.Read(bytes)) > 0;)
        {
            // The decoder keeps an incomplete character for the next read.
            var text = chars.AsSpan(0, _decoder!.GetChars(bytes, 0, read, chars, 0));
            for (int end; (end = text.IndexOf('\n')) >= 0; text = text[(end + 1)..])
            {
                _partial.Append(text[..end]);
                lines.Add(_partial.ToString().Trim('\r', '\uFEFF'));
                _partial.Clear();
            }

            _partial.Append(text);
        }

        return true;
    }

    public void Dispose() => _stream.Dispose();

    /// <summary>Chat logs are UTF-16 and game logs are UTF-8, but the first bytes decide, not the folder.</summary>
    private bool FindEncoding()
    {
        if (_stream.Length < 3)
        {
            return false;
        }

        Span<byte> head = stackalloc byte[3];
        _stream.ReadExactly(head);
        (var encoding, _stream.Position) = head switch
        {
            [0xFF, 0xFE, ..] => (Encoding.Unicode, 2),
            [0xFE, 0xFF, ..] => (Encoding.BigEndianUnicode, 2),
            [0xEF, 0xBB, 0xBF] => (Encoding.UTF8, 3),
            [_, 0, _] => (Encoding.Unicode, 0),
            _ => (Encoding.UTF8, 0L),
        };
        _decoder = encoding.GetDecoder();
        return true;
    }
}
