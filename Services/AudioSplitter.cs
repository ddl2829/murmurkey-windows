namespace WindowsPtt.Services;

/// <summary>
/// Cuts long 16-bit PCM audio into pieces no longer than a limit, choosing each cut at the
/// quietest moment in the last part of the allowed span, so cuts fall in pauses between words.
/// </summary>
public static class AudioSplitter
{
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Hop = TimeSpan.FromMilliseconds(20);
    // Cuts are looked for in the last 40% of each piece, so no piece ends up very short.
    private const double SearchFrom = 0.6;

    /// <summary>Byte offsets where the audio should be cut; empty when it already fits.</summary>
    public static List<int> FindCuts(ReadOnlySpan<byte> pcm, int bytesPerSecond, int blockAlign, TimeSpan maxPiece)
    {
        var cuts = new List<int>();
        var maxBytes = Align((int)(maxPiece.TotalSeconds * bytesPerSecond), blockAlign);
        var windowBytes = Math.Max(blockAlign, Align((int)(Window.TotalSeconds * bytesPerSecond), blockAlign));
        var hopBytes = Math.Max(blockAlign, Align((int)(Hop.TotalSeconds * bytesPerSecond), blockAlign));
        var start = 0;
        while (pcm.Length - start > maxBytes)
        {
            var from = start + Align((int)(maxBytes * SearchFrom), blockAlign);
            var to = start + maxBytes - windowBytes;
            var best = to;
            var bestLevel = double.MaxValue;
            for (var offset = from; offset <= to; offset += hopBytes)
            {
                var level = Energy(pcm.Slice(offset, windowBytes));
                if (level < bestLevel)
                {
                    bestLevel = level;
                    best = offset;
                }
            }

            var cut = best + Align(windowBytes / 2, blockAlign);
            cuts.Add(cut);
            start = cut;
        }

        return cuts;
    }

    private static int Align(int bytes, int blockAlign) => bytes - bytes % blockAlign;

    private static double Energy(ReadOnlySpan<byte> pcm)
    {
        double sum = 0;
        for (var i = 0; i + 1 < pcm.Length; i += 2)
        {
            double sample = (short)(pcm[i] | (pcm[i + 1] << 8));
            sum += sample * sample;
        }

        return sum;
    }
}
