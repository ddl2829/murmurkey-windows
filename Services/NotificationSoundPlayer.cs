using System.Media;

namespace WindowsPtt.Services;

public sealed class NotificationSoundPlayer
{
    private static readonly byte[] ListeningCue = BuildPopWave(
        sampleRate: 22050,
        durationMs: 38,
        frequencyHz: 740.0,
        peakAmplitude: 0.09);

    public void PlayListeningCue()
    {
        _ = Task.Run(() =>
        {
            try
            {
                using var stream = new MemoryStream(ListeningCue, writable: false);
                using var player = new SoundPlayer(stream);
                player.PlaySync();
            }
            catch
            {
            }
        });
    }

    private static byte[] BuildPopWave(int sampleRate, int durationMs, double frequencyHz, double peakAmplitude)
    {
        var sampleCount = sampleRate * durationMs / 1000;
        var pcmData = new byte[sampleCount * sizeof(short)];

        for (var i = 0; i < sampleCount; i++)
        {
            var time = (double)i / sampleRate;
            var attack = Math.Min(1.0, i / (sampleRate * 0.003));
            var decay = Math.Exp(-time * 42.0);
            var envelope = attack * decay;
            var sample = Math.Sin(2.0 * Math.PI * frequencyHz * time) * envelope * peakAmplitude;
            var value = (short)(sample * short.MaxValue);
            BitConverter.GetBytes(value).CopyTo(pcmData, i * sizeof(short));
        }

        return BuildWaveFile(pcmData, sampleRate);
    }

    private static byte[] BuildWaveFile(byte[] pcmData, int sampleRate)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        var byteRate = sampleRate * channels * bitsPerSample / 8;
        var blockAlign = (short)(channels * bitsPerSample / 8);

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + pcmData.Length);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write(bitsPerSample);
        writer.Write("data"u8.ToArray());
        writer.Write(pcmData.Length);
        writer.Write(pcmData);
        writer.Flush();
        return stream.ToArray();
    }
}
