using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class AudioSplitterTests
{
    private const int SampleRate = 16000;
    private const int BytesPerSecond = SampleRate * 2;
    private static readonly TimeSpan MaxPiece = TimeSpan.FromSeconds(13);

    /// <summary>16-bit mono PCM: a loud tone everywhere except the given quiet spans (in seconds).</summary>
    private static byte[] Speech(double seconds, params (double From, double To)[] pauses)
    {
        var samples = (int)(seconds * SampleRate);
        var pcm = new byte[samples * 2];
        for (var i = 0; i < samples; i++)
        {
            var time = (double)i / SampleRate;
            var quiet = pauses.Any(pause => time >= pause.From && time < pause.To);
            var value = quiet ? (short)0 : (short)(8000 * Math.Sin(2 * Math.PI * 220 * time));
            pcm[i * 2] = (byte)value;
            pcm[i * 2 + 1] = (byte)(value >> 8);
        }

        return pcm;
    }

    [Fact]
    public void ShortAudioIsNotCut()
    {
        Assert.Empty(AudioSplitter.FindCuts(Speech(12), BytesPerSecond, 2, MaxPiece));
    }

    [Fact]
    public void LongAudioIsCutInsideThePause()
    {
        var cut = Assert.Single(AudioSplitter.FindCuts(Speech(20, (10.0, 10.6)), BytesPerSecond, 2, MaxPiece));

        var seconds = (double)cut / BytesPerSecond;
        Assert.InRange(seconds, 10.0, 10.6);
    }

    [Fact]
    public void WithoutPausesEveryPieceStillFits()
    {
        var pcm = Speech(40);

        var cuts = AudioSplitter.FindCuts(pcm, BytesPerSecond, 2, MaxPiece);

        var bounds = cuts.Prepend(0).Append(pcm.Length).ToList();
        Assert.All(bounds.Zip(bounds.Skip(1)), piece =>
        {
            Assert.True(piece.Second > piece.First);
            Assert.True(piece.Second - piece.First <= MaxPiece.TotalSeconds * BytesPerSecond);
            Assert.Equal(0, piece.First % 2);
        });
    }
}