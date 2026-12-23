using System.Text;

namespace LogCheck;

/// <summary>Reads what is appended to one file that another program keeps open. Returns whole lines only.</summary>
internal sealed class LogTail(string path) : IDisposable
{
    private readonly FileStream _stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
    private readonly StringBuilder _partial = new();
    private Decoder? _decoder;

    /// <summary>The first bytes of the file: "UTF-16 LE", "UTF-16 BE", "UTF-8 with mark" or "no mark".</summary>
    public string Encoding { get; private set; } = "empty";

    /// <summary>The length seen through the open handle, which is the one that can be trusted.</summary>
    public long Length => _stream.Length;

    public List<string> ReadNewLines()
    {
        var lines = new List<string>();
        if (_decoder is null)
        {
            if (_stream.Length < 3)
            {
                return lines;
            }

            byte[] head = new byte[3];
            _stream.ReadExactly(head);
            (Encoding, var encoding, _stream.Position) = head switch
            {
                [0xFF, 0xFE, ..] => ("UTF-16 LE", System.Text.Encoding.Unicode, 2),
                [0xFE, 0xFF, ..] => ("UTF-16 BE", System.Text.Encoding.BigEndianUnicode, 2),
                [0xEF, 0xBB, 0xBF] => ("UTF-8 with mark", System.Text.Encoding.UTF8, 3),
                _ => ("no mark", System.Text.Encoding.UTF8, 0L),
            };
            _decoder = encoding.GetDecoder(); // remembers half a character between reads
        }

        byte[] bytes = new byte[16 * 1024];
        char[] chars = new char[bytes.Length + 2];
        for (int read; (read = _stream.Read(bytes)) > 0;)
        {
            int count = _decoder.GetChars(bytes, 0, read, chars, 0);
            foreach (char c in chars.AsSpan(0, count))
            {
                if (c != '\n')
                {
                    _partial.Append(c);
                    continue;
                }

                lines.Add(_partial.ToString().TrimEnd('\r').TrimStart('\uFEFF'));
                _partial.Clear();
            }
        }

        return lines;
    }

    public void Dispose() => _stream.Dispose();
}
