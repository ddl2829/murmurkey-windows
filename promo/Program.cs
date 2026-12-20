using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using WindowsPtt.Config;
using WindowsPtt.Services;
using WindowsPtt.UI;

namespace MurmurKey.Promo;

/// <summary>
/// Renders promo/out/murmurkey-promo.mp4 (30 s) or, with --sixty, murmurkey-promo-60.mp4. The dashboard and Settings frames are the real
/// MurmurKey windows, drawn offscreen from sample data in an isolated folder; the desktop,
/// editor, and overlay scenes are drawn here to match the app's overlay and palette. The
/// soundtrack is mixed from the voiceover and music in promo/audio (see <see cref="Soundtrack"/>).
/// Usage: dotnet run --project promo [-- [--sixty] [--stills | --soundtrack] [--ffmpeg path\to\ffmpeg.exe]]
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var repo = FindRepository();
        var outDir = Path.Combine(repo, "promo", "out");
        Directory.CreateDirectory(outDir);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();

        var ffmpegIndex = Array.IndexOf(args, "--ffmpeg");
        var ffmpeg = ffmpegIndex >= 0 && ffmpegIndex + 1 < args.Length ? args[ffmpegIndex + 1] : "ffmpeg";
        var audioDir = Path.Combine(repo, "promo", "audio");
        var sixty = args.Contains("--sixty");
        var soundtrack = sixty ? Soundtrack.Sixty : Soundtrack.Thirty;
        var suffix = sixty ? "-60" : string.Empty;
        if (args.Contains("--soundtrack"))
        {
            return MixSoundtrack(ffmpeg, soundtrack, audioDir, Path.Combine(outDir, $"soundtrack{suffix}.wav"));
        }

        using var assets = PromoAssets.Create(repo, outDir);
        var video = new PromoVideo(assets, sixty);

        var atIndex = Array.IndexOf(args, "--at");
        var stillsOnly = args.Contains("--stills") || atIndex >= 0;
        var stillTimes = atIndex >= 0 && atIndex + 1 < args.Length
            ? args[atIndex + 1].Split(',').Select(value => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture)).ToArray()
            : sixty
            ? new[] { 1.8, 6.0, 11.0, 14.0, 19.5, 21.5, 26.0, 29.5, 35.0, 37.0, 40.5, 42.5, 46.0, 47.6, 52.5, 57.5 }
            : new[] { 2.5, 6.5, 9.2, 10.6, 12.8, 14.3, 16.4, 18.0, 19.6, 22.0, 24.5, 28.0 };
        foreach (var time in stillTimes)
        {
            using var still = video.Render(time);
            still.Save(Path.Combine(outDir, $"still{suffix}-{time:00.0}.png"), ImageFormat.Png);
        }

        Console.WriteLine($"Stills written to {outDir}");
        if (stillsOnly) return 0;

        var output = Path.Combine(outDir, $"murmurkey-promo{suffix}.mp4");
        return Encode(video, ffmpeg, soundtrack.FfmpegArguments(audioDir), output);
    }

    /// <summary>Writes the soundtrack alone, for listening to the mix without rendering video.</summary>
    private static int MixSoundtrack(string ffmpeg, Soundtrack soundtrack, string audioDir, string output)
    {
        // Input 0 is a silent placeholder so the voice and music keep their input numbers.
        var start = new ProcessStartInfo(ffmpeg,
            $"-y -loglevel error -f lavfi -i anullsrc {soundtrack.FfmpegArguments(audioDir)} -map [aout] -t {soundtrack.Duration} \"{output}\"")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start ffmpeg.");
        try { process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { }
        Console.Error.Write(process.StandardError.ReadToEnd());
        process.WaitForExit();
        Console.WriteLine(process.ExitCode == 0 ? $"Soundtrack written to {output}" : $"ffmpeg exited with {process.ExitCode}");
        return process.ExitCode;
    }

    private static int Encode(PromoVideo video, string ffmpeg, string soundtrack, string output)
    {
        var start = new ProcessStartInfo(ffmpeg,
            $"-y -loglevel error -f rawvideo -pix_fmt bgra -s {PromoVideo.Width}x{PromoVideo.Height} -r {PromoVideo.Fps} -i - " +
            $"{soundtrack} -map 0:v -map [aout] -t {video.Duration} " +
            $"-c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart \"{output}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start ffmpeg.");
        try { process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { }

        var frameBytes = new byte[PromoVideo.Width * PromoVideo.Height * 4];
        var stdin = process.StandardInput.BaseStream;
        var frames = (int)(video.Duration * PromoVideo.Fps);
        for (var frame = 0; frame < frames; frame++)
        {
            using var bitmap = video.Render((double)frame / PromoVideo.Fps);
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (var row = 0; row < bitmap.Height; row++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + row * data.Stride, frameBytes, row * bitmap.Width * 4, bitmap.Width * 4);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            stdin.Write(frameBytes);
            if (frame % 90 == 0) Console.WriteLine($"Frame {frame}/{frames}");
        }

        stdin.Close();
        process.WaitForExit();
        Console.WriteLine(process.ExitCode == 0 ? $"Video written to {output}" : $"ffmpeg exited with {process.ExitCode}");
        return process.ExitCode;
    }

    private static string FindRepository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WindowsPtt.csproj")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Run from inside the MurmurKey repository.");
    }
}

/// <summary>Images the video is built from: key art, the app icon, and offscreen captures of the app.</summary>
internal sealed class PromoAssets : IDisposable
{
    public required Bitmap Hero { get; init; }
    public required Bitmap HeroBlurred { get; init; }
    public required Bitmap End { get; init; }
    public required Bitmap Icon { get; init; }
    public required Bitmap DashboardBefore { get; init; }
    public required Bitmap DashboardAfter { get; init; }
    public required Bitmap Settings { get; init; }

    // 60-second cut.
    public required Bitmap HookArt { get; init; }
    public required Bitmap PrivateArt { get; init; }
    public required Bitmap Settings60 { get; init; }
    public required Rectangle Settings60FirstRule { get; init; }
    public required Rectangle Settings60Names { get; init; }
    public required Bitmap DashboardSearch { get; init; }
    public required Rectangle DashboardTimeCard { get; init; }

    public static PromoAssets Create(string repo, string outDir)
    {
        var concepts = Path.Combine(repo, "docs", "concepts");
        var hero = LoadOrFallback(Path.Combine(concepts, "promo-key-art-hero.png"));
        var end = LoadOrFallback(Path.Combine(concepts, "promo-key-art-end.png"));

        // Sample history lives in an isolated folder, never in the user's MurmurKey data.
        var sampleDir = Path.Combine(outDir, "sample-data");
        Directory.CreateDirectory(sampleDir);
        var historyPath = Path.Combine(sampleDir, "history.json");
        File.Delete(historyPath);
        var history = new DictationHistory(historyPath);
        SampleHistory.Seed(history);

        var before = Capture(new DashboardForm(history, () => { }, _ => { }), form =>
        {
            var dashboard = (DashboardForm)form;
            dashboard.SetHotkey("Right Ctrl");
            dashboard.RefreshResults(selectLatest: true);
            dashboard.SetStatus("Ready. Hold Right Ctrl to dictate.", AppActivity.Ready);
        });
        history.Add(SampleHistory.Newest);
        var timeCard = Rectangle.Empty;
        var after = Capture(new DashboardForm(history, () => { }, _ => { }), form =>
        {
            var dashboard = (DashboardForm)form;
            dashboard.SetHotkey("Right Ctrl");
            dashboard.RefreshResults(selectLatest: true);
            dashboard.SetStatus("Ready. Hold Right Ctrl to dictate.", AppActivity.Ready);
        }, form => timeCard = Locate(form, c => c is Panel && c.AccessibleName == "TIME SAVED"));
        var search = Capture(new DashboardForm(history, () => { }, _ => { }), form =>
        {
            var dashboard = (DashboardForm)form;
            dashboard.SetHotkey("Right Ctrl");
            dashboard.RefreshResults(selectLatest: true);
            dashboard.SetStatus("Ready. Hold Right Ctrl to dictate.", AppActivity.Ready);
            Find(form, c => c is TextBox && c.AccessibleName == "Search dictations")!.Text = "onboarding";
        });

        var settings = new AppSettings
        {
            WakePhrase = true,
            Dictionary =
            [
                new DictionaryEntry { Heard = "cloud code", Replacement = "Claude Code" },
                new DictionaryEntry { Heard = "get hub", Replacement = "GitHub" },
                new DictionaryEntry { Heard = "pre a", Replacement = "Priya" },
                new DictionaryEntry { Heard = "um", Replacement = "" },
                new DictionaryEntry { Heard = "post gress", Replacement = "PostgreSQL" }
            ],
            Vocabulary = ["Kubernetes", "Figma", "onboarding"],
            MicrophoneName = string.Empty,
            WhisperExecutablePath = @"C:\Users\Alex\AppData\Local\MurmurKey\Runtime\whisper.cpp\v1.8.4\Release\whisper-cli.exe",
            WhisperModelPath = @"C:\Users\Alex\AppData\Local\MurmurKey\Models\ggml-small.bin"
        };
        var settingsImage = Capture(new SettingsForm(settings), null);

        // The 60-second cut's Settings use generic names only.
        var settings60 = new AppSettings
        {
            WakePhrase = true,
            Dictionary =
            [
                new DictionaryEntry { Heard = "pre a", Replacement = "Priya" },
                new DictionaryEntry { Heard = "shiv on", Replacement = "Siobhan" },
                new DictionaryEntry { Heard = "um", Replacement = "" }
            ],
            Vocabulary = ["Priya", "Siobhan", "Sam"],
            MicrophoneName = string.Empty,
            WhisperExecutablePath = settings.WhisperExecutablePath,
            WhisperModelPath = settings.WhisperModelPath
        };
        Rectangle firstRule = Rectangle.Empty, names = Rectangle.Empty;
        var settings60Image = Capture(new SettingsForm(settings60), null, form =>
        {
            var rules = (ListBox)Find(form, c => c is ListBox && c.AccessibleName == "Dictionary corrections")!;
            var list = Locate(form, c => c == rules);
            firstRule = new Rectangle(list.X, list.Y, list.Width, rules.ItemHeight);
            names = Locate(form, c => c == Find(form, x => x is TextBox && x.AccessibleName?.StartsWith("Names and terms") == true)!.Parent);
        });

        return new PromoAssets
        {
            Hero = hero,
            HeroBlurred = Blur(hero, 14),
            End = end,
            Icon = new Bitmap(Path.Combine(repo, "Assets", "tray-icon.png")),
            DashboardBefore = before,
            DashboardAfter = after,
            Settings = settingsImage,
            HookArt = LoadOrFallback(Path.Combine(concepts, "promo60-key-art-hook.png")),
            PrivateArt = LoadOrFallback(Path.Combine(concepts, "promo60-key-art-private.png")),
            Settings60 = settings60Image,
            Settings60FirstRule = firstRule,
            Settings60Names = names,
            DashboardSearch = search,
            DashboardTimeCard = timeCard
        };
    }

    private static Control? Find(Control root, Func<Control, bool> match) =>
        root.Controls.Cast<Control>().Select(c => match(c) ? c : Find(c, match)).FirstOrDefault(c => c is not null);

    /// <summary>A control's bounds in its form's client coordinates, which match the captured image.</summary>
    private static Rectangle Locate(Form form, Func<Control, bool> match)
    {
        var control = Find(form, match) ?? throw new InvalidOperationException("Control to highlight not found.");
        return form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
    }

    /// <summary>Draws a form offscreen and returns its client area.</summary>
    private static Bitmap Capture(Form form, Action<Form>? setup, Action<Form>? measure = null)
    {
        using (form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-6000, 100);
            form.ShowInTaskbar = false;
            form.Opacity = 0.01;
            form.Show();
            setup?.Invoke(form);
            Application.DoEvents();
            form.Opacity = 1;
            using var whole = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(whole, new Rectangle(Point.Empty, form.Size));
            var origin = form.PointToScreen(Point.Empty);
            var client = new Rectangle(origin.X - form.Left, origin.Y - form.Top, form.ClientSize.Width, form.ClientSize.Height);
            var image = whole.Clone(client, PixelFormat.Format32bppArgb);
            measure?.Invoke(form);
            form.Close();
            return image;
        }
    }

    private static Bitmap LoadOrFallback(string path)
    {
        if (File.Exists(path))
        {
            using var loaded = new Bitmap(path);
            return new Bitmap(loaded);
        }

        // Until key art exists: a slate gradient with a soft cyan glow.
        var bitmap = new Bitmap(1920, 1080);
        using var g = Graphics.FromImage(bitmap);
        using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 1920, 1080), Color.FromArgb(14, 19, 27), Color.FromArgb(27, 36, 48), 30f);
        g.FillRectangle(brush, 0, 0, 1920, 1080);
        using var glow = new System.Drawing.Drawing2D.GraphicsPath();
        glow.AddEllipse(900, 200, 1100, 800);
        using var glowBrush = new System.Drawing.Drawing2D.PathGradientBrush(glow) { CenterColor = Color.FromArgb(120, 14, 116, 144), SurroundColors = [Color.FromArgb(0, 14, 116, 144)] };
        g.FillPath(glowBrush, glow);
        return bitmap;
    }

    private static Bitmap Blur(Bitmap source, int factor)
    {
        using var small = new Bitmap(Math.Max(1, source.Width / factor), Math.Max(1, source.Height / factor));
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.DrawImage(source, new Rectangle(0, 0, small.Width, small.Height));
        }

        var blurred = new Bitmap(1920, 1080);
        using (var g = Graphics.FromImage(blurred))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(small, new Rectangle(-20, -20, 1960, 1120));
        }

        return blurred;
    }

    public void Dispose()
    {
        Hero.Dispose();
        HeroBlurred.Dispose();
        End.Dispose();
        Icon.Dispose();
        DashboardBefore.Dispose();
        DashboardAfter.Dispose();
        Settings.Dispose();
        HookArt.Dispose();
        PrivateArt.Dispose();
        Settings60.Dispose();
        DashboardSearch.Dispose();
    }
}

/// <summary>Plausible dictations from the last two weeks, with generic names and paths.</summary>
internal static class SampleHistory
{
    public const string PushToTalkText = "Can we move the design review to Thursday afternoon? I'd like Priya to walk us through the new onboarding flow.";
    public const string HandsFreeBefore = "The login button overlaps the footer on small screens, see";
    public const string ScreenshotPath = @"C:\Users\Alex\AppData\Local\MurmurKey\Screenshots\screenshot-20261218-142233-108.png";
    public const string HandsFreeAfter = "and it only happens in dark mode.";

    public static DictationResult Newest => new(DateTimeOffset.Now, PushToTalkText, 7.4, true);

    private static readonly string[] Lines =
    [
        "Remind me to renew the domain before the end of the month and update the billing contact.",
        "Thanks for the detailed notes. I'll fold the pricing feedback into Friday's update.",
        "Add a retry with backoff around the upload call, and log the request ID when it fails.",
        "Pick up the framed prints on the way home and grab coffee beans.",
        "Quick summary for the standup: the export fix is merged, the onboarding copy is in review, and I'm pairing with Sam on caching this afternoon.",
        $"{HandsFreeBefore} {ScreenshotPath} {HandsFreeAfter}",
        "Let's keep the first release small: dictation, history, and the dictionary. Everything else can wait for feedback.",
        "Book a table for four on Saturday at seven, somewhere quiet near the river.",
        "Rename the settings key to keep model loaded and migrate the old value on startup.",
        "Draft reply: happy to help with the workshop, but I can only do the morning session."
    ];

    public static void Seed(DictationHistory history)
    {
        var random = new Random(42);
        var now = DateTimeOffset.Now;
        // Oldest first: history.Add puts each entry at the top.
        for (var i = 39; i >= 0; i--)
        {
            var text = Lines[i % Lines.Length];
            var when = now.AddHours(-(i * 7.5 + random.NextDouble() * 3) - 0.4);
            var words = text.Split(' ').Length;
            history.Add(new DictationResult(when, text, Math.Round(words / 2.6 + random.NextDouble() * 2, 1), i != 3));
        }
    }
}
