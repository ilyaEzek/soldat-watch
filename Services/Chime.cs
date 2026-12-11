using System.IO;
using System.Media;

namespace SoldatWatch.Services;

/// <summary>Короткий «динь-дон» о появлении игрока — синтезируется в память, без файлов.</summary>
public static class Chime
{
    private static SoundPlayer? _player;

    public static void Play()
    {
        try
        {
            _player ??= CreatePlayer();
            _player.Play(); // воспроизведение в фоне, UI не блокируется
            Log.Write("chime: сигнал проигран");
        }
        catch (Exception ex)
        {
            Log.Write("chime: не удалось воспроизвести: " + ex.Message);
        }
    }

    private static SoundPlayer CreatePlayer()
    {
        const int sampleRate = 22050;
        var samples = new List<short>();

        void Tone(double freq, double seconds)
        {
            var n = (int)(sampleRate * seconds);
            for (var i = 0; i < n; i++)
            {
                var attack = Math.Min(1.0, i / (0.008 * sampleRate));
                var release = Math.Min(1.0, (n - i) / (0.06 * sampleRate));
                var value = Math.Sin(2 * Math.PI * freq * i / sampleRate) * 0.45 * attack * release;
                samples.Add((short)(value * short.MaxValue));
            }
        }

        Tone(880, 0.16);
        Tone(1318.51, 0.30);

        using var wav = new MemoryStream();
        var dataSize = samples.Count * 2;

        wav.Write("RIFF"u8);
        WriteInt(wav, 36 + dataSize);
        wav.Write("WAVE"u8);
        wav.Write("fmt "u8);
        WriteInt(wav, 16);
        WriteShort(wav, 1);   // PCM
        WriteShort(wav, 1);   // моно
        WriteInt(wav, sampleRate);
        WriteInt(wav, sampleRate * 2);
        WriteShort(wav, 2);   // выравнивание блока
        WriteShort(wav, 16);  // бит на сэмпл
        wav.Write("data"u8);
        WriteInt(wav, dataSize);
        foreach (var sample in samples)
        {
            wav.WriteByte((byte)(sample & 0xFF));
            wav.WriteByte((byte)((sample >> 8) & 0xFF));
        }

        return new SoundPlayer(new MemoryStream(wav.ToArray()));
    }

    private static void WriteInt(MemoryStream stream, int value)
    {
        stream.WriteByte((byte)value);
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)(value >> 16));
        stream.WriteByte((byte)(value >> 24));
    }

    private static void WriteShort(MemoryStream stream, short value)
    {
        stream.WriteByte((byte)value);
        stream.WriteByte((byte)(value >> 8));
    }
}
