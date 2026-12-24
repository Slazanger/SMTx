using System.Buffers.Binary;
using System.Text;
using SMTx.App;

namespace SMTx.MapCheck;

/// <summary>Writes the picture of the app in the form that each system wants for programs and installers.</summary>
internal static class IconFiles
{
    // The names that Apple gave to PNG pictures of these sizes. "Retina" ones have names of their own.
    private static readonly (string Name, int Size)[] MacPictures =
        [("ic07", 128), ("ic08", 256), ("ic09", 512), ("ic10", 1024), ("ic11", 32), ("ic12", 64), ("ic13", 256), ("ic14", 512)];

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "smtx.png"), AppPicture.Draw(512));
        File.WriteAllBytes(Path.Combine(folder, "smtx.ico"), Windows([16, 20, 24, 32, 40, 48, 64, 128, 256]));
        File.WriteAllBytes(Path.Combine(folder, "smtx.icns"), Mac());
        Console.WriteLine($"Wrote smtx.png, smtx.ico and smtx.icns to {folder}");
    }

    private static byte[] Windows(int[] sizes)
    {
        var pictures = sizes.Select(AppPicture.Draw).ToArray();
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write((ushort)0);
        writer.Write((ushort)1); // an icon, not a cursor
        writer.Write((ushort)sizes.Length);
        int start = 6 + (16 * sizes.Length);
        for (int i = 0; i < sizes.Length; i++)
        {
            byte side = (byte)(sizes[i] % 256); // 0 means 256
            writer.Write(side);
            writer.Write(side);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(pictures[i].Length);
            writer.Write(start);
            start += pictures[i].Length;
        }

        foreach (byte[] picture in pictures)
        {
            writer.Write(picture);
        }

        return file.ToArray();
    }

    private static byte[] Mac()
    {
        using var body = new MemoryStream();
        foreach (var (name, size) in MacPictures)
        {
            Add(body, name, AppPicture.Draw(size));
        }

        using var file = new MemoryStream();
        Add(file, "icns", body.ToArray());
        return file.ToArray();
    }

    private static void Add(MemoryStream file, string name, byte[] content)
    {
        Span<byte> head = stackalloc byte[8];
        Encoding.ASCII.GetBytes(name, head);
        BinaryPrimitives.WriteInt32BigEndian(head[4..], content.Length + 8);
        file.Write(head);
        file.Write(content);
    }
}
