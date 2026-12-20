using System.Globalization;
using System.Text;

namespace MurmurKey.Promo;

/// <summary>
/// The voiceover and music: an ffmpeg input list and filter graph that cut the ElevenLabs
/// voiceover into its lines, place each line at its scene, and lay them over the Flow Music bed,
/// which ducks while the voice is speaking.
/// </summary>
internal sealed record Soundtrack(
    string VoiceFile,
    string MusicFile,
    double Duration,
    double VoiceGainDb,
    double BedGainDb,
    double MusicOffset,
    double? MusicEnd,
    (double From, double To, double At)[] Lines)
{
    /// <summary>
    /// The 30-second cut. Each line's span in the voiceover file and where it starts in the video;
    /// lines start about 0.2 s after their scene does (scene starts are in <see cref="PromoVideo"/>).
    /// </summary>
    public static Soundtrack Thirty { get; } = new("voiceover-take1.mp3", "music-tech-horizon.mp3", 30, 11, -13, 0, null,
    [
        (0.00, 4.40, 0.25),   // "Meet MurmurKey. Hold a key, say it... it's typed."         Title
        (4.50, 11.45, 4.47),  // "Hold Right Control and talk ... where you were typing."    Push to talk
        (11.60, 15.70, 11.61), // "Double-press for hands-free. Right Alt drops in a screenshot."
        (15.85, 18.15, 17.12), // "Or just say: start transcription."                         Wake phrase
        (18.35, 21.15, 20.57), // "Every dictation, saved and searchable."                    Dashboard
        (21.30, 22.70, 23.55), // "Teach it your words."                                       Dictionary
        (22.85, 26.59, 25.70)  // "MurmurKey. Private dictation that stays on your PC."      End card
    ]);

    /// <summary>
    /// The 60-second cut (promo/plan-60s.md), from voiceover60-take1.mp3. Lines are cut in the
    /// pauses about 0.12 s before and 0.16 s after their voiced sound and start 0.2 s into their
    /// scene. The bed starts 1 s in so its final chord (from 55.2 s in the track) lands under the
    /// end card, and its abrupt end at 57.6 s is faded.
    /// </summary>
    public static Soundtrack Sixty { get; } = new("voiceover60-take1.mp3", "music60-murmurkey.mp3", 60, 12, -13.5, 1.0, 57.6,
    [
        (0.00, 2.60, 0.10),    // "Your thoughts move faster than your fingers."                Hook
        (3.28, 7.35, 3.68),    // "MurmurKey turns speech into text, anywhere on Windows."      Title
        (7.92, 14.62, 8.88),   // "Hold Right Control and talk ... where you were typing."      Push to talk
        (15.20, 20.66, 17.18), // "Chat. Code. Notes. If it takes Control V ..."               Everywhere
        (21.19, 27.45, 23.68), // "Double-press for hands-free. Right Alt adds ..."            Coding agent
        (28.01, 32.54, 31.38), // "Hands busy? Turn on the wake phrase ..."                    Wake phrase
        (32.96, 37.63, 38.08), // "Teach it your words. Fix what it mishears ..."              Your words
        (38.13, 41.24, 43.98), // "Your recent dictations, saved and searchable."              History
        (41.74, 47.30, 48.28), // "Recognition runs on your PC. No account ..."                Private
        (47.74, 50.60, 54.88)  // "MurmurKey. Say it, and it's typed."                         End card
    ]);

    /// <summary>ffmpeg arguments for inputs 1 (voice) and 2 (music) and an audio output labelled [aout].</summary>
    public string FfmpegArguments(string audioDir)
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

        // A bed that ends early fades over its last 0.6 s instead of stopping dead.
        var bedTail = MusicEnd is { } end ? Invariant($"afade=t=out:st={end - 0.6}:d=0.6,") : string.Empty;
        var bedIn = MusicOffset > 0 ? Invariant($"afade=t=in:d=0.4,adelay={(int)Math.Round(MusicOffset * 1000)}:all=1,") : string.Empty;
        graph.Append(string.Concat(Enumerable.Range(0, Lines.Length).Select(i => $"[v{i}]")))
             .Append(Invariant($"amix=inputs={Lines.Length}:normalize=0,volume={VoiceGainDb}dB,aformat=sample_rates=48000:channel_layouts=stereo,apad=whole_dur={Duration},asplit[voice][key];"))
             // Measured on the 30-second stems: the bed sits about 7 dB under the voice in the
             // pauses and 16-21 dB under it while a line plays.
             .Append(Invariant($"[2:a]aformat=sample_rates=48000:channel_layouts=stereo,{bedTail}{bedIn}apad=whole_dur={Duration},atrim=0:{Duration},asetpts=PTS-STARTPTS,volume={BedGainDb}dB,"))
             .Append(Invariant($"afade=t=out:st={Duration - 0.6}:d=0.6[bed];"))
             .Append("[bed][key]sidechaincompress=threshold=0.03:ratio=4:attack=30:release=500[ducked];")
             .Append("[voice][ducked]amix=inputs=2:normalize=0,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000,aformat=channel_layouts=stereo[aout]");

        return $"-i \"{voice}\" -i \"{music}\" -filter_complex \"{graph}\"";
    }

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);
}
