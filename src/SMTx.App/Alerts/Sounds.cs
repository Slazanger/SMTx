using System.Buffers.Binary;
using SMTx.App.Resources;

namespace SMTx.App.Alerts;

/// <summary>One of the app's sounds. The ID is saved in alert rules, so it must never change.</summary>
public sealed record AlertSound(string Id, Func<string> Name);

/// <summary>The app's sounds. They are generated here, so there are no files to ship.</summary>
public static class Sounds
{
    private const int Rate = 44100;

    public static IReadOnlyList<AlertSound> All { get; } =
    [
        new("woop", () => Strings.SoundWoop),
        new("ping", () => Strings.SoundPing),
        new("alarm", () => Strings.SoundAlarm),
    ];

    /// <summary>A sound as a mono WAV file. An unknown ID gives the first sound.</summary>
    /// <param name="volume">From 0 to 1.</param>
    public static byte[] Make(string id, double volume)
    {
        double[] samples = id switch
        {
            // A clear bell that fades out.
            "ping" => Tones((1320, 1320, 0.45, true)),

            // Two tones, three times.
            "alarm" => Tones([.. Enumerable.Repeat(new[] { (988.0, 988.0, 0.11, false), (740.0, 740.0, 0.11, false) }, 3).SelectMany(pair => pair)]),

            // Two rising tones.
            _ => Tones((380, 1150, 0.2, false), (380, 1150, 0.26, false)),
        };

        // Perceived loudness is roughly a square.
        double loudness = Math.Clamp(volume, 0, 1) * Math.Clamp(volume, 0, 1) * 0.8;
        byte[] file = new byte[44 + (samples.Length * 2)];
        "RIFF"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), file.Length - 8);
        "WAVEfmt "u8.CopyTo(file.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(24), Rate);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(28), Rate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(34), 16);
        "data"u8.CopyTo(file.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(40), samples.Length * 2);
        for (int i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(44 + (i * 2)), (short)(samples[i] * loudness * short.MaxValue));
        }

        return file;
    }

    private static double[] Tones(params (double From, double To, double Seconds, bool Fades)[] tones)
    {
        var samples = new List<double>();
        foreach (var (from, to, seconds, fades) in tones)
        {
            int count = (int)(seconds * Rate);
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double part = (double)i / count;
                phase += Math.Tau * (from + ((to - from) * part)) / Rate;

                // Fade in and out briefly, otherwise the sound would click.
                double edge = Math.Min(1, Math.Min(i, count - i) / (0.006 * Rate));
                samples.Add(edge * (fades ? Math.Pow(1 - part, 2) : 1) * ((0.8 * Math.Sin(phase)) + (0.2 * Math.Sin(2 * phase))));
            }
        }

        return [.. samples];
    }
}
