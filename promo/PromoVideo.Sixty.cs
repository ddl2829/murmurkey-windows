using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MurmurKey.Promo;

/// <summary>
/// The 60-second timeline (promo/plan-60s.md). Scene starts and the beats inside each scene are
/// placed at the measured times of their cue words in voiceover60-take1.mp3, each line starting
/// 0.2 s after its scene (see <see cref="Soundtrack"/>).
/// </summary>
internal sealed partial class PromoVideo
{
    private (double Start, Action<Graphics, double> Draw, double FadeIn)[] SixtyScenes() =>
    [
        (0.0, Hook, 0),
        (3.6, Title, Fade),
        // "Hold" at 0.2 s, "Let go" at 4.4 s.
        (8.8, (g, t) => PushToTalkAt(g, t, pressAt: 0.25, releaseAt: 4.4, pasteAt: 5.0), Fade),
        (17.1, Everywhere, QuickFade),
        // "Double-press" at 0.2 s, "Right Alt" at 2.15 s, "coding agent" at 5.8 s.
        (23.6, (g, t) => HandsFreeAt(g, t, startAt: 0.65, shotAt: 2.15, stopAt: 4.6, pasteAt: 5.05, agent: true), QuickFade),
        // "start transcription" from 3.5 s to 4.45 s; the listener answers after a short silence.
        (31.3, (g, t) => WakePhraseAt(g, t, sayAt: 3.3, heardAt: 5.05, "Turn on Wake phrase in Settings. The phrase is yours to change."), QuickFade),
        (38.0, YourWords, Fade),
        (43.9, History, Fade),
        (48.2, Private, Fade),
        (54.8, EndCard, Fade)
    ];

    private void Hook(Graphics g, double t)
    {
        // A push-in of under 5%, anchored left of center so the text lines' tips stay in frame.
        const float anchor = 0.35f;
        var zoom = 1 + 0.045 * Math.Clamp(t / 3.6, 0, 1);
        var image = _assets.HookArt;
        var scale = Math.Max((double)Width / image.Width, (double)Height / image.Height) * zoom;
        var w = (float)(image.Width * scale);
        var h = (float)(image.Height * scale);
        var x = anchor * Width - anchor * w;
        var y = (Height - h) / 2;
        g.DrawImage(image, x, y, w, h);

        // The text lines brighten on "faster" (1.24 s): a soft cyan glow drawn over their region.
        var glow = Ease((t - 1.24) / 0.35) * (0.75 + 0.25 * Math.Sin(t * 3));
        if (glow > 0)
        {
            var region = new RectangleF(x + 1180 * (float)scale, y + 380 * (float)scale, 360 * (float)scale, 170 * (float)scale);
            using var path = new GraphicsPath();
            path.AddEllipse(region);
            using var brush = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb((int)(90 * glow), Cyan),
                SurroundColors = [Color.FromArgb(0, Cyan)]
            };
            g.FillPath(brush, path);
        }
    }

    private void Everywhere(Graphics g, double t)
    {
        // "Chat" 0.2 s, "Code" 0.87 s, "Notes" 1.61 s, "Control V" 3.47 s.
        DrawDesktop(g);
        var windows = new[]
        {
            (Cue: 0.2, Title: "Team chat", Dark: false, Body: "Sam: Can you send the notes from today?\n\nYou: ", Paste: "Sure, I'll send them right after lunch."),
            (Cue: 0.87, Title: "upload.ts", Dark: true, Body: "async function upload(file) {\n  ", Paste: "// Retry with backoff and log the request ID."),
            (Cue: 1.61, Title: "Notes", Dark: false, Body: "Launch ideas\n\n", Paste: "A shorter onboarding, and a clearer pricing page.")
        };
        for (var i = 0; i < windows.Length; i++)
        {
            var (cue, title, dark, body, paste) = windows[i];
            var rect = new RectangleF(105 + i * 585, 300, 540, 360);
            var text = body + (t >= cue ? Typed(paste, (t - cue) / 0.3) : string.Empty);
            DrawMiniWindow(g, rect, title, text, dark, t);
            var ring = t >= cue && t < cue + 0.7 ? 1 - (t - cue) / 0.7 : 0;
            if (ring > 0)
            {
                using var pen = new Pen(Color.FromArgb((int)(230 * ring), Cyan), 4);
                using var path = Rounded(RectangleF.Inflate(rect, 5, 5), 15);
                g.DrawPath(pen, path);
            }
        }

        if (t >= 3.2) DrawKeycap(g, "Ctrl + V", t >= 3.47 && t < 3.85, t, taps: 0);
        DrawCaption(g, "Chat. Code. Notes.", "If it takes Ctrl+V, it takes your voice.", t, 0);
    }

    private void YourWords(Graphics g, double t)
    {
        // "Fix" 1.66 s, "names" 3.98 s.
        DrawBackdrop(g);
        var image = _assets.Settings60;
        // Slightly smaller than in the 30-second cut, so the overlay inset fits beside the window.
        var zoom = 0.97f + (float)(t * 0.006);
        var rect = new RectangleF(1880 - image.Width * zoom, (Height - image.Height * zoom) / 2, image.Width * zoom, image.Height * zoom);
        DrawWindow(g, image, rect, Ease(t / 0.4));

        RectangleF Map(Rectangle r) => new(rect.X + r.X * zoom, rect.Y + r.Y * zoom, r.Width * zoom, r.Height * zoom);
        var row = Ease((t - 1.66) / 0.3) * (t < 3.98 ? 1 : 1 - Ease((t - 3.98) / 0.3));
        var names = Ease((t - 3.98) / 0.3);
        foreach (var (target, alpha) in new[] { (_assets.Settings60FirstRule, row), (_assets.Settings60Names, names) })
        {
            if (alpha <= 0) continue;
            using var pen = new Pen(Color.FromArgb((int)(240 * alpha), Cyan), 4);
            using var path = Rounded(RectangleF.Inflate(Map(target), 6, 6), 10);
            g.DrawPath(pen, path);
        }

        // The live preview already shows the corrected name.
        var inset = Ease((t - 2.2) / 0.3);
        if (inset > 0)
        {
            DrawOverlay(g, Listening, "Listening", "Release Right Ctrl to transcribe", "Can you ask Priya to review the onboarding copy?", inset, null, centerX: 470);
        }

        DrawSideCaption(g, "Teach it your words.", "Fix what it mishears, and list the names you use, so it spells them your way.", t);
    }

    private void History(Graphics g, double t)
    {
        // "saved" 1.96 s: the new dictation arrives and the totals tick up. "searchable" 2.54 s: a search filters the list.
        DrawBackdrop(g);
        var zoom = 1.08f + (float)(t * 0.01);
        var size = _assets.DashboardBefore.Size;
        var rect = new RectangleF(1880 - size.Width * zoom, (Height - size.Height * zoom) / 2, size.Width * zoom, size.Height * zoom);
        DrawWindow(g, _assets.DashboardBefore, rect, Ease(t / 0.4));
        if (t >= 1.96) DrawImageAlpha(g, _assets.DashboardAfter, rect, (float)Ease((t - 1.96) / 0.35));
        if (t >= 2.54) DrawImageAlpha(g, _assets.DashboardSearch, rect, (float)Ease((t - 2.54) / 0.3));

        var card = Ease((t - 1.96) / 0.25) * (1 - Ease((t - 3.2) / 0.4));
        if (card > 0)
        {
            var r = _assets.DashboardTimeCard;
            using var pen = new Pen(Color.FromArgb((int)(240 * card), Cyan), 4);
            using var path = Rounded(RectangleF.Inflate(new RectangleF(rect.X + r.X * zoom, rect.Y + r.Y * zoom, r.Width * zoom, r.Height * zoom), 6, 6), 12);
            g.DrawPath(pen, path);
        }

        DrawSideCaption(g, "Search your recent dictations.", "Kept on your PC. Time saved is an estimate against 80 wpm typing.", t);
    }

    private void Private(Graphics g, double t)
    {
        // Chips on "Recognition" 0.2 s, "No account" 2.56 s, and "Your voice" 3.6 s.
        DrawCover(g, _assets.PrivateArt, 1.0 + t * 0.006, 0.6f);
        using (var shade = new LinearGradientBrush(new Rectangle(0, 0, 1000, Height), Color.FromArgb(170, 8, 11, 16), Color.FromArgb(0, 8, 11, 16), 0f))
        {
            g.FillRectangle(shade, 0, 0, 1000, Height);
        }

        var chips = new[] { (0.2, "Runs on your PC"), (2.56, "No account"), (3.6, "No cloud transcription") };
        using var font = new Font("Segoe UI Semibold", 34, FontStyle.Regular, GraphicsUnit.Pixel);
        for (var i = 0; i < chips.Length; i++)
        {
            var (cue, text) = chips[i];
            var appear = Ease((t - cue) / 0.35);
            if (appear <= 0) continue;
            var textSize = TextRenderer.MeasureText(text, font);
            var chip = new RectangleF(110 - (float)(24 * (1 - appear)), 380 + i * 110, textSize.Width + 96, 80);
            using (var fill = new SolidBrush(Color.FromArgb((int)(225 * appear), 15, 34, 66)))
            using (var border = new Pen(Color.FromArgb((int)(255 * appear), Cyan), 2))
            using (var path = Rounded(chip, 40))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            using (var dot = new SolidBrush(Color.FromArgb((int)(255 * appear), Cyan)))
            {
                g.FillEllipse(dot, chip.X + 30, chip.Y + 32, 16, 16);
            }

            DrawText(g, text, 34, FontStyle.Bold, Color.White, chip.X + 62, chip.Y + 18, appear);
        }
    }

    /// <summary>A small generic app window: light for chat and notes, dark for a code editor.</summary>
    private static void DrawMiniWindow(Graphics g, RectangleF rect, string title, string text, bool dark, double t)
    {
        DrawShadow(g, rect, 12);
        var body = dark ? Color.FromArgb(24, 30, 42) : Color.White;
        var bar = dark ? Color.FromArgb(34, 42, 56) : Color.FromArgb(243, 245, 248);
        using (var path = Rounded(rect, 12))
        using (var brush = new SolidBrush(body))
        {
            g.FillPath(brush, path);
        }

        using (var path = Rounded(new RectangleF(rect.X, rect.Y, rect.Width, 46), 12, bottom: false))
        using (var brush = new SolidBrush(bar))
        {
            g.FillPath(brush, path);
        }

        using var titleFont = new Font("Segoe UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, title, titleFont, new Rectangle((int)rect.X + 20, (int)rect.Y, (int)rect.Width - 40, 46),
            dark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105), TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var caret = (t * 1.6) % 1 < 0.6 ? "|" : "\u2009";
        using var textFont = dark ? new Font("Consolas", 21, FontStyle.Regular, GraphicsUnit.Pixel) : new Font("Segoe UI", 22, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, text + caret, textFont, new Rectangle((int)rect.X + 26, (int)rect.Y + 70, (int)rect.Width - 52, (int)rect.Height - 90),
            dark ? Color.FromArgb(203, 213, 225) : Color.FromArgb(27, 36, 48), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
    }

    /// <summary>A generic coding-agent prompt in a terminal-style window, with the dictation pasted at the prompt.</summary>
    private static void DrawTerminal(Graphics g, double t, string title, string text, double flash)
    {
        var window = new RectangleF(470, 215, 1060, 600);
        DrawShadow(g, window, 12);
        using (var path = Rounded(window, 12))
        using (var body = new SolidBrush(Color.FromArgb(17, 22, 32)))
        {
            g.FillPath(body, path);
        }

        using (var bar = new SolidBrush(Color.FromArgb(30, 37, 50)))
        using (var path = Rounded(new RectangleF(window.X, window.Y, window.Width, 56), 12, bottom: false))
        {
            g.FillPath(bar, path);
        }

        if (flash > 0)
        {
            // A light flash under the text. High-quality compositing blends in linear light, which
            // turns even a faint white wash over a dark window into a flat grey, so this fill uses
            // ordinary blending.
            var quality = g.CompositingQuality;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            using (var white = new SolidBrush(Color.FromArgb((int)(60 * flash), 255, 255, 255)))
            using (var path = Rounded(window, 12))
            {
                g.FillPath(white, path);
            }

            g.CompositingQuality = quality;
        }
        using var titleFont = new Font("Segoe UI", 19, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, title, titleFont, new Rectangle((int)window.X + 24, (int)window.Y, 700, 56), Color.FromArgb(148, 163, 184),
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        using var mono = new Font("Consolas", 24, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, "Ready. Describe the change you want.", mono, new Rectangle((int)window.X + 40, (int)window.Y + 84, (int)window.Width - 80, 40),
            Color.FromArgb(100, 116, 139), TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, ">", mono, new Rectangle((int)window.X + 40, (int)window.Y + 140, 30, 40), Cyan, TextFormatFlags.NoPrefix);
        var caret = (t * 1.6) % 1 < 0.6 ? "\u258F" : "\u2009";
        TextRenderer.DrawText(g, text + caret, mono, new Rectangle((int)window.X + 72, (int)window.Y + 140, (int)window.Width - 112, (int)window.Height - 170),
            Color.FromArgb(226, 232, 240), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);


    }
}
