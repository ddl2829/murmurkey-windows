using System.Globalization;
using System.Text;

namespace MurmurKey.Promo;

/// <summary>
/// The voiceover and music: an ffmpeg input list and filter graph that cut the ElevenLabs
/// voiceover into its seven lines, place each line at its scene, and lay them over the
/// Flow Music bed, which ducks while the voice is speaking.
/// </summary>
internal static class Soundtrack
{
    public const string VoiceFile = "voiceover-take1.mp3";
    public const string MusicFile = "music-tech-horizon.mp3";

    /// <summary>
    /// Each line's span in the voiceover file and where it starts in the video. Lines start
    /// about 0.2 s after their scene does (scene starts are in <see cref="PromoVideo"/>).
    /// </summary>
    private static readonly (double From, double To, double At)[] Lines =
    [
        (0.00, 4.40, 0.25),   // "Meet MurmurKey. Hold a key, say it... it's typed."         Title
        (4.50, 11.45, 4.47),  // "Hold Right Control and talk ... where you were typing."    Push to talk
        (11.60, 15.70, 11.61), // "Double-press for hands-free. Right Alt drops in a screenshot."
        (15.85, 18.15, 17.12), // "Or just say: start transcription."                         Wake phrase
        (18.35, 21.15, 20.57), // "Every dictation, saved and searchable."                    Dashboard
        (21.30, 22.70, 23.55), // "Teach it your words."                                       Dictionary
        (22.85, 26.59, 25.70)  // "MurmurKey. Private dictation that stays on your PC."      End card
    ];

    /// <summary>ffmpeg arguments for inputs 1 (voice) and 2 (music) and an audio output labelled [aout].</summary>
    public static string FfmpegArguments(string audioDir)
    {
        var voice = Path.Combine(audioDir, VoiceFile);
        var music = Path.Combine(audioDir, MusicFile);
        if (!File.Exists(voice) || !File.Exists(music))
        {
            throw new FileNotFoundException($"Soundtrack needs {VoiceFile} and {MusicFile} in {audioDir}.");
        }

        var graph = new StringBuilder();
        for (var i = 0; i < Lines.Length; i++)
        {
            var (from, to, at) = Lines[i];
            graph.Append(Invariant($"[1:a]atrim={from}:{to},asetpts=PTS-STARTPTS,afade=t=in:d=0.03,afade=t=out:st={to - from - 0.08}:d=0.08,"))
                 .Append(Invariant($"adelay={(int)Math.Round(at * 1000)}:all=1[v{i}];"));
        }

        graph.Append(string.Concat(Enumerable.Range(0, Lines.Length).Select(i => $"[v{i}]")))
             .Append(Invariant($"amix=inputs={Lines.Length}:normalize=0,volume=11dB,aformat=sample_rates=48000:channel_layouts=stereo,apad=whole_dur={PromoVideo.Duration},asplit[voice][key];"))
             // Measured on the stems: the bed sits about 7 dB under the voice in the pauses and
             // 16-21 dB under it while a line plays.
             .Append(Invariant($"[2:a]atrim=0:{PromoVideo.Duration},asetpts=PTS-STARTPTS,aformat=sample_rates=48000:channel_layouts=stereo,volume=-13dB,"))
             .Append(Invariant($"afade=t=out:st={PromoVideo.Duration - 0.6}:d=0.6[bed];"))
             .Append("[bed][key]sidechaincompress=threshold=0.03:ratio=4:attack=30:release=500[ducked];")
             .Append("[voice][ducked]amix=inputs=2:normalize=0,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000,aformat=channel_layouts=stereo[aout]");

        return $"-i \"{voice}\" -i \"{music}\" -filter_complex \"{graph}\"";
    }

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);
}
