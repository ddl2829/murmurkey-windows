using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MurmurKey.Promo;

/// <summary>
/// The promo timelines: the 30-second cut (seven scenes) or the 60-second cut (ten scenes, in
/// PromoVideo.Sixty.cs), joined by short crossfades and each timed to its voiceover line (see
/// <see cref="Soundtrack"/>).
/// </summary>
internal sealed partial class PromoVideo
{
    public const int Width = 1920;
    public const int Height = 1080;
    public const int Fps = 30;
    private const double Fade = 0.5;
    // Between two desktop scenes a long dissolve shows both editors' text at once; keep it short.
    private const double QuickFade = 0.25;

    // The app's brand navy and the overlay's on-navy state colors (Theme and ActivityPalette.OnNavy).
    private static readonly Color Slate = Color.FromArgb(15, 34, 66);
    private static readonly Color Cyan = Color.FromArgb(34, 211, 238);
    private static readonly Color Mist = Color.FromArgb(160, 177, 202);
    private static readonly Color Listening = Color.FromArgb(248, 113, 113);
    private static readonly Color Transcribing = Color.FromArgb(165, 180, 252);

    // The desktop scenes imitate a display at 150% scaling, so the overlay reads clearly in 1080p.
    private const float UiScale = 1.5f;

    private readonly PromoAssets _assets;
    private readonly (double Start, Action<Graphics, double> Draw, double FadeIn)[] _scenes;

    public PromoVideo(PromoAssets assets, bool sixty = false)
    {
        _assets = assets;
        Duration = sixty ? 60 : 30;
        _scenes = sixty ? SixtyScenes() :
        [
            (0.0, Title, 0),
            (4.4, PushToTalk, Fade),
            (11.5, HandsFree, QuickFade),
            (17.1, WakePhrase, QuickFade),
            (20.5, Dashboard, Fade),
            (23.5, Dictionary, Fade),
            (25.6, EndCard, Fade)
        ];
    }

    public double Duration { get; }

    public Bitmap Render(double time)
    {
        var frame = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(frame);
        Prepare(g);
        var index = Array.FindLastIndex(_scenes, scene => scene.Start <= time);
        var (start, draw, _) = _scenes[index];
        var end = index + 1 < _scenes.Length ? _scenes[index + 1].Start : Duration;
        draw(g, time - start);

        // Fade into the next scene over the end of this one; the next scene starts at its time zero.
        if (index + 1 < _scenes.Length && time > end - _scenes[index + 1].FadeIn)
        {
            var next = _scenes[index + 1];
            DrawLayer(g, (float)((time - (end - next.FadeIn)) / next.FadeIn), layer => next.Draw(layer, 0));
        }

        // Fade in from black at the start and out at the end.
        var edge = Math.Min(time / 0.4, (Duration - time) / 0.6);
        if (edge < 1)
        {
            using var black = new SolidBrush(Color.FromArgb((int)(255 * (1 - Math.Clamp(edge, 0, 1))), 0, 0, 0));
            g.FillRectangle(black, 0, 0, Width, Height);
        }

        return frame;
    }

    // ---------- Scenes ----------

    private void Title(Graphics g, double t)
    {
        DrawCover(g, _assets.Hero, 1.0 + t * 0.012, 0.6f);
        // Darken the left so the title reads over any art.
        using (var shade = new LinearGradientBrush(new Rectangle(0, 0, 1100, Height), Color.FromArgb(200, 10, 14, 20), Color.FromArgb(0, 10, 14, 20), 0f))
        {
            g.FillRectangle(shade, 0, 0, 1100, Height);
        }

        var appear = Ease(t / 0.9);
        var x = 140 - (float)(30 * (1 - appear));
        DrawIcon(g, new RectangleF(x, 330, 112, 112), appear);
        DrawText(g, "MurmurKey", 108, FontStyle.Bold, Color.White, x, 450, appear);
        DrawText(g, "Hold a key. Say it. It's typed.", 44, FontStyle.Regular, Color.FromArgb(226, 232, 240), x + 4, 600, Ease((t - 0.5) / 0.9));
        DrawText(g, "Private, on-device dictation for Windows", 28, FontStyle.Regular, Cyan, x + 6, 672, Ease((t - 1.0) / 0.9));
    }

    // The 30-second voiceover says "Hold" at 0.2 s and "Let go" at 4.3 s.
    private void PushToTalk(Graphics g, double t) => PushToTalkAt(g, t, pressAt: 0.5, releaseAt: 4.35, pasteAt: 4.95);

    private void PushToTalkAt(Graphics g, double t, double pressAt, double releaseAt, double pasteAt)
    {
        var listening = t >= pressAt && t < releaseAt;
        var spoken = Words(SampleHistory.PushToTalkText, (t - pressAt - 0.5) / (releaseAt - pressAt - 0.8));
        var pasted = t >= pasteAt ? Typed(SampleHistory.PushToTalkText, (t - pasteAt) / 0.35) : string.Empty;

        DrawDesktop(g);
        DrawEditor(g, t, "Design review — Draft", "To: Design team\nSubject: Review time\n\nHi all,\n\n" + pasted, flash: 0);
        if (t < releaseAt + 0.7)
        {
            var transcribing = t >= releaseAt;
            var popIn = Ease((t - pressAt) / 0.25);
            var popOut = t > pasteAt ? 1 - Ease((t - pasteAt) / 0.3) : 1;
            if (t >= pressAt)
            {
                DrawOverlay(g, transcribing ? Transcribing : Listening,
                    transcribing ? "Transcribing" : "Listening",
                    transcribing ? "Your text will be pasted where you were typing" : "Release Right Ctrl to transcribe · double-press for hands-free",
                    transcribing ? string.Empty : spoken, Math.Min(popIn, popOut), null);
            }
        }

        DrawKeycap(g, "Right Ctrl", listening, t, taps: 0);
        DrawCaption(g, t < releaseAt ? "Hold Right Ctrl and talk." : "Let go. It's typed where you were.",
            t < releaseAt ? "See your words as you say them." : "Transcribed on your PC, in about a second.", t, t < releaseAt ? 0 : releaseAt);
    }

    // The 30-second voiceover says "Double-press" at 0.25 s and "Right Alt" at 2.2 s.
    private void HandsFree(Graphics g, double t) => HandsFreeAt(g, t, startAt: 0.65, shotAt: 2.3, stopAt: 4.0, pasteAt: 4.45, agent: false);

    /// <summary>Hands-free dictation with a Right Alt screenshot; <paramref name="agent"/> pastes into a coding-agent prompt instead of a bug report.</summary>
    private void HandsFreeAt(Graphics g, double t, double startAt, double shotAt, double stopAt, double pasteAt, bool agent)
    {
        var before = SampleHistory.HandsFreeBefore;
        var spokenBefore = Words(before, (t - startAt - 0.2) / (shotAt - startAt - 0.3));
        var spokenAfter = t > shotAt + 0.3 ? Words(SampleHistory.HandsFreeAfter, (t - shotAt - 0.4) / (stopAt - shotAt - 0.6)) : string.Empty;
        var preview = t < shotAt ? spokenBefore : $"{before} [screenshot 1] {spokenAfter}".TrimEnd();
        var full = $"{before} {SampleHistory.ScreenshotPath} {SampleHistory.HandsFreeAfter}";
        var pasted = t >= pasteAt ? Typed(full, (t - pasteAt) / 0.35) : string.Empty;
        var flash = t >= shotAt && t < shotAt + 0.5 ? 1 - (t - shotAt) / 0.5 : 0;

        DrawDesktop(g);
        if (agent) DrawTerminal(g, t, "Coding agent", pasted, flash);
        else DrawEditor(g, t, "Bug report — Draft", "Checkout page, staging build\n\nSteps to reproduce:\n\n" + pasted, flash);
        if (t >= startAt && t < pasteAt + 0.3)
        {
            var popIn = Ease((t - startAt) / 0.25);
            var popOut = t > pasteAt ? 1 - Ease((t - pasteAt) / 0.3) : 1;
            var stopped = t >= stopAt;
            DrawOverlay(g, stopped ? Transcribing : Listening,
                stopped ? "Transcribing" : "Hands-free listening",
                stopped ? "Your text will be pasted where you were typing" : "Press Right Ctrl to finish · Right Alt: screenshot",
                stopped ? string.Empty : preview, Math.Min(popIn, popOut),
                t >= shotAt && t < shotAt + 1.4 ? "Screenshot 1 saved" : null);
        }

        if (t >= shotAt - 0.15 && t < shotAt + 0.6)
        {
            DrawKeycap(g, "Right Alt", t >= shotAt && t < shotAt + 0.35, t, taps: 0);
        }
        else
        {
            DrawKeycap(g, "Right Ctrl", (t > 0.15 && t < 0.3) || (t > 0.45 && t < 0.6) || (t > stopAt - 0.15 && t < stopAt), t, taps: t < startAt + 0.6 ? 2 : 0);
        }

        var second = agent
            ? ("Right Alt adds a screenshot's file path.", "For agents that can open local files.")
            : ("Right Alt drops in a screenshot.", "Its file path lands right where you said it.");
        DrawCaption(g, t < shotAt - 0.2 ? "Double-press for hands-free." : second.Item1,
            t < shotAt - 0.2 ? "Talk as long as you like." : second.Item2, t, t < shotAt - 0.2 ? 0 : shotAt - 0.2);
    }

    // The 30-second voiceover says "start transcription" from 0.85 s to 2.1 s.
    private void WakePhrase(Graphics g, double t) =>
        WakePhraseAt(g, t, sayAt: 0.75, heardAt: 2.1, "Say \u201Cstart transcription\u201D. The phrase is yours to change.");

    private void WakePhraseAt(Graphics g, double t, double sayAt, double heardAt, string detail)
    {
        DrawDesktop(g);
        var spoken = t > heardAt + 0.4 ? Words("Ideas for the launch post: lead with privacy, then speed.", (t - heardAt - 0.4) / 0.9) : string.Empty;
        DrawEditor(g, t, "Launch notes", "Launch notes\n\n", flash: 0);
        if (t >= heardAt)
        {
            DrawOverlay(g, Listening, "Hands-free listening", "Say \"stop transcription\" or press Right Ctrl to finish", spoken, Ease((t - heardAt) / 0.25), null);
        }

        DrawSpeechBubble(g, "\u201Cstart transcription\u201D", t, Ease((t - sayAt) / 0.3) * (t < heardAt + 0.6 ? 1 : 1 - Ease((t - heardAt - 0.6) / 0.3)));
        DrawCaption(g, "Or don't touch the keyboard at all.", detail, t, 0);
    }

    private void Dashboard(Graphics g, double t)
    {
        DrawBackdrop(g);
        var image = t < 1.1 ? _assets.DashboardBefore : _assets.DashboardAfter;
        var zoom = 1.08f + (float)(t * 0.012);
        var rect = new RectangleF(1880 - image.Width * zoom, (Height - image.Height * zoom) / 2, image.Width * zoom, image.Height * zoom);
        DrawWindow(g, image, rect, Ease(t / 0.4));
        if (t >= 1.1 && t < 1.5)
        {
            // Briefly blend from the old frame so the new dictation slides in softly.
            DrawImageAlpha(g, _assets.DashboardBefore, rect, (float)(1 - (t - 1.1) / 0.4));
        }

        DrawSideCaption(g, "Every dictation, kept and searchable.", "History stays on your PC. Copy anything back, and watch the time you've saved add up.", t);
    }

    private void Dictionary(Graphics g, double t)
    {
        DrawBackdrop(g);
        var image = _assets.Settings;
        var zoom = 1.04f + (float)(t * 0.01);
        var rect = new RectangleF(1880 - image.Width * zoom, (Height - image.Height * zoom) / 2, image.Width * zoom, image.Height * zoom);
        DrawWindow(g, image, rect, Ease(t / 0.4));

        // Outline the Dictionary section of the right column.
        var glow = (float)Ease((t - 0.5) / 0.5);
        if (glow > 0)
        {
            var section = new RectangleF(rect.X + 494 * zoom, rect.Y + 368 * zoom, 466 * zoom, 440 * zoom);
            using var pen = new Pen(Color.FromArgb((int)(230 * glow), Cyan), 4);
            using var path = Rounded(section, 14);
            g.DrawPath(pen, path);
        }

        DrawSideCaption(g, "Teach it your words.", "Fix names it mishears, and give Whisper a hint for jargon so it spells it right the first time.", t);
    }

    private void EndCard(Graphics g, double t)
    {
        DrawCover(g, _assets.End, 1.04 - t * 0.012, 0.5f);
        using (var shade = new LinearGradientBrush(new Rectangle(0, 540, Width, 540), Color.FromArgb(0, 8, 11, 16), Color.FromArgb(220, 8, 11, 16), 90f))
        {
            g.FillRectangle(shade, 0, 540, Width, 540);
        }

        var appear = Ease(t / 0.8);
        DrawCentered(g, "MurmurKey", 96, FontStyle.Bold, Color.White, 690, appear);
        DrawCentered(g, "Less typing. More room to think.", 38, FontStyle.Regular, Color.FromArgb(226, 232, 240), 822, Ease((t - 0.35) / 0.8));
        DrawCentered(g, "Runs on your PC with whisper.cpp  ·  No account  ·  No cloud", 24, FontStyle.Regular, Cyan, 892, Ease((t - 0.7) / 0.8));
    }

    // ---------- Shared pieces ----------

    private void DrawDesktop(Graphics g)
    {
        g.DrawImage(_assets.HeroBlurred, 0, 0, Width, Height);
        using var dim = new SolidBrush(Color.FromArgb(110, 8, 11, 16));
        g.FillRectangle(dim, 0, 0, Width, Height);
    }

    private void DrawBackdrop(Graphics g)
    {
        DrawDesktop(g);
        using var dim = new SolidBrush(Color.FromArgb(70, 8, 11, 16));
        g.FillRectangle(dim, 0, 0, Width, Height);
    }

    /// <summary>A generic text editor window with a blinking caret after the text.</summary>
    private static void DrawEditor(Graphics g, double t, string title, string text, double flash)
    {
        var window = new RectangleF(470, 215, 1060, 600);
        DrawShadow(g, window, 12);
        using (var path = Rounded(window, 12))
        using (var body = new SolidBrush(Color.White))
        {
            g.FillPath(body, path);
        }

        using (var bar = new SolidBrush(Color.FromArgb(243, 245, 248)))
        using (var path = Rounded(new RectangleF(window.X, window.Y, window.Width, 56), 12, bottom: false))
        {
            g.FillPath(bar, path);
        }

        using var titleFont = new Font("Segoe UI", 19, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, title, titleFont, new Rectangle((int)window.X + 24, (int)window.Y, 700, 56), Color.FromArgb(71, 85, 105),
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        foreach (var (dx, symbol) in new[] { (150, "—"), (100, "☐"), (50, "✕") })
        {
            TextRenderer.DrawText(g, symbol, titleFont, new Rectangle((int)(window.Right - dx), (int)window.Y, 40, 56), Color.FromArgb(100, 116, 139),
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        var caret = (t * 1.6) % 1 < 0.6 ? "|" : "\u2009";
        using var textFont = new Font("Segoe UI", 25, FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, text + caret, textFont, new Rectangle((int)window.X + 40, (int)window.Y + 84, (int)window.Width - 80, (int)window.Height - 110),
            Color.FromArgb(27, 36, 48), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);

        if (flash > 0)
        {
            using var white = new SolidBrush(Color.FromArgb((int)(200 * flash), 255, 255, 255));
            using var path = Rounded(window, 12);
            g.FillPath(white, path);
        }
    }

    /// <summary>MurmurKey's on-screen overlay, drawn with the app's own layout at 150% scale.</summary>
    private static void DrawOverlay(Graphics g, Color dot, string title, string hint, string preview, double alpha, string? flash, float? centerX = null)
    {
        if (alpha <= 0) return;
        float S(float value) => value * UiScale;
        const int previewCharacters = 180;
        if (preview.Length > previewCharacters) preview = "…" + preview[^previewCharacters..].TrimStart();

        using var titleFont = new Font("Segoe UI", S(14), FontStyle.Bold, GraphicsUnit.Pixel);
        using var hintFont = new Font("Segoe UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel);
        using var previewFont = new Font("Segoe UI", S(14.67f), FontStyle.Regular, GraphicsUnit.Pixel);
        var width = (int)S(560);
        var textLeft = (int)(S(18) + S(12) + S(14));
        var textWidth = width - textLeft - (int)S(18);
        var height = (int)S(58);
        if (preview.Length > 0)
        {
            var measured = TextRenderer.MeasureText(preview, previewFont, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            height += Math.Min(measured.Height, previewFont.Height * 3) + (int)S(8);
        }

        var rise = (float)(16 * (1 - alpha));
        var bounds = new Rectangle((int)((centerX ?? Width / 2f) - width / 2f), (int)(Height - height - S(40) + rise), width, height);
        using var layer = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var lg = Graphics.FromImage(layer))
        {
            Prepare(lg);
            lg.Clear(Color.Transparent);
            using (var background = new SolidBrush(Slate))
            using (var path = Rounded(new RectangleF(0, 0, width, height), S(8)))
            {
                lg.FillPath(background, path);
            }

            // The app icon's voice bars, as TranscriptionOverlay draws them.
            using (var brush = new SolidBrush(dot))
            {
                var bar = S(14) / 4.2f;
                var gap = (S(14) - bar * 3) / 2;
                foreach (var (i, level) in new[] { (0, 0.55f), (1, 1f), (2, 0.55f) })
                {
                    var h = S(18) * level;
                    using var path = Rounded(new RectangleF(S(18) + i * (bar + gap), S(11) + (S(18) - h) / 2, bar, h), bar / 2);
                    lg.FillPath(brush, path);
                }
            }

            const TextFormatFlags line = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(lg, title, titleFont, new Rectangle(textLeft, (int)S(8), textWidth, titleFont.Height + 3), Color.FromArgb(241, 245, 249), Slate, line);
            TextRenderer.DrawText(lg, flash ?? hint, hintFont, new Rectangle(textLeft, (int)S(30), textWidth, hintFont.Height + 3),
                flash is null ? Mist : Color.FromArgb(241, 245, 249), Slate, line);
            if (preview.Length > 0)
            {
                var top = (int)S(58);
                TextRenderer.DrawText(lg, preview, previewFont, new Rectangle(textLeft, top, textWidth, height - top - (int)S(8)), Color.FromArgb(226, 232, 240), Slate,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            }
        }

        DrawShadow(g, bounds, 14, (float)alpha);
        DrawImageAlpha(g, layer, bounds, (float)(alpha * 0.96));
    }

    /// <summary>A keycap in the lower left that shows which key is pressed.</summary>
    private static void DrawKeycap(Graphics g, string label, bool pressed, double t, int taps)
    {
        var cap = new RectangleF(110, 900 + (pressed ? 6 : 0), 250, 100);
        if (pressed)
        {
            using var halo = new SolidBrush(Color.FromArgb(70, Cyan));
            using var haloPath = Rounded(RectangleF.Inflate(cap, 10, 10), 26);
            g.FillPath(halo, haloPath);
        }
        else
        {
            using var edge = new SolidBrush(Color.FromArgb(10, 14, 20));
            using var edgePath = Rounded(new RectangleF(cap.X, cap.Y + 10, cap.Width, cap.Height), 18);
            g.FillPath(edge, edgePath);
        }

        using (var face = new LinearGradientBrush(cap, pressed ? Color.FromArgb(40, 62, 80) : Color.FromArgb(52, 64, 82), pressed ? Color.FromArgb(28, 44, 58) : Color.FromArgb(34, 43, 56), 90f))
        using (var path = Rounded(cap, 18))
        using (var border = new Pen(pressed ? Cyan : Color.FromArgb(71, 85, 105), 2))
        {
            g.FillPath(face, path);
            g.DrawPath(border, path);
        }

        DrawText(g, label, 30, FontStyle.Bold, pressed ? Color.White : Color.FromArgb(203, 213, 225), cap.X, cap.Y + 26, 1, cap.Width, center: true);
        if (taps > 0)
        {
            DrawText(g, "×2", 30, FontStyle.Bold, Cyan, cap.Right + 18, cap.Y + 26, 1);
        }
    }

    private static void DrawSpeechBubble(Graphics g, string text, double t, double alpha)
    {
        if (alpha <= 0) return;
        var bubble = new RectangleF(80, 885, 430, 100);
        using (var fill = new SolidBrush(Color.FromArgb((int)(235 * alpha), 22, 28, 37)))
        using (var border = new Pen(Color.FromArgb((int)(255 * alpha), Cyan), 2))
        using (var path = Rounded(bubble, 26))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        // Voice bars that move while the phrase is spoken.
        for (var i = 0; i < 5; i++)
        {
            var level = 0.35 + 0.65 * Math.Abs(Math.Sin(t * 9 + i * 1.3));
            var barHeight = (float)(56 * level);
            using var bar = new SolidBrush(Color.FromArgb((int)(255 * alpha), Cyan));
            using var path = Rounded(new RectangleF(bubble.X + 28 + i * 16, bubble.Y + (bubble.Height - barHeight) / 2, 9, barHeight), 4.5f);
            g.FillPath(bar, path);
        }

        DrawText(g, text, 30, FontStyle.Regular, Color.FromArgb((int)(255 * alpha), 241, 245, 249), bubble.X + 128, bubble.Y + 30, 1);
    }

    private static void DrawCaption(Graphics g, string caption, string detail, double t, double changedAt)
    {
        var appear = Ease((t - changedAt) / 0.45);
        var y = 70 + (float)(12 * (1 - appear));
        DrawText(g, caption, 52, FontStyle.Bold, Color.White, 110, y, appear, shadow: true);
        DrawText(g, detail, 30, FontStyle.Regular, Color.FromArgb(203, 213, 225), 112, y + 72, Ease((t - changedAt - 0.15) / 0.45), shadow: true);
    }

    private static void DrawSideCaption(Graphics g, string caption, string detail, double t)
    {
        var appear = Ease((t - 0.15) / 0.5);
        DrawText(g, caption, 54, FontStyle.Bold, Color.White, 110 - (float)(20 * (1 - appear)), 380, appear, width: 560, shadow: true);
        DrawText(g, detail, 30, FontStyle.Regular, Color.FromArgb(203, 213, 225), 112, 560, Ease((t - 0.4) / 0.5), width: 520, shadow: true);
    }

    private void DrawIcon(Graphics g, RectangleF rect, double alpha) => DrawImageAlpha(g, _assets.Icon, rect, (float)alpha);

    private static void DrawWindow(Graphics g, Image image, RectangleF rect, double alpha)
    {
        DrawShadow(g, rect, 10, (float)alpha);
        DrawImageAlpha(g, image, rect, (float)alpha);
    }

    // ---------- Drawing helpers ----------

    private static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.CompositingQuality = CompositingQuality.HighQuality;
    }

    private static void DrawLayer(Graphics g, float alpha, Action<Graphics> draw)
    {
        using var layer = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (var lg = Graphics.FromImage(layer))
        {
            Prepare(lg);
            draw(lg);
        }

        DrawImageAlpha(g, layer, new RectangleF(0, 0, Width, Height), Math.Clamp(alpha, 0, 1));
    }

    private static void DrawImageAlpha(Graphics g, Image image, RectangleF rect, float alpha)
    {
        if (alpha <= 0) return;
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
        g.DrawImage(image, Rectangle.Round(rect), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
    }

    /// <summary>Fills the frame with an image, cropped to 16:9 and zoomed about a horizontal focus point.</summary>
    private static void DrawCover(Graphics g, Image image, double zoom, float focusX)
    {
        var scale = Math.Max((double)Width / image.Width, (double)Height / image.Height) * zoom;
        var w = (float)(image.Width * scale);
        var h = (float)(image.Height * scale);
        g.DrawImage(image, (Width - w) * focusX, (Height - h) / 2, w, h);
    }

    private static void DrawShadow(Graphics g, RectangleF rect, float radius, float alpha = 1)
    {
        for (var i = 1; i <= 8; i++)
        {
            using var brush = new SolidBrush(Color.FromArgb((int)(16 * alpha), 0, 0, 0));
            using var path = Rounded(new RectangleF(rect.X - i * 2, rect.Y - i + 10, rect.Width + i * 4, rect.Height + i * 3), radius + i * 2);
            g.FillPath(brush, path);
        }
    }

    private static GraphicsPath Rounded(RectangleF r, float radius, bool bottom = true)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        if (bottom)
        {
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        }
        else
        {
            path.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        }

        path.CloseFigure();
        return path;
    }

    private static void DrawText(Graphics g, string text, float size, FontStyle style, Color color, float x, float y, double alpha,
        float width = 1700, bool center = false, bool shadow = false)
    {
        if (alpha <= 0) return;
        using var font = new Font("Segoe UI", size, style, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = center ? StringAlignment.Center : StringAlignment.Near };
        var rect = new RectangleF(x, y, width, 400);
        if (shadow)
        {
            using var shade = new SolidBrush(Color.FromArgb((int)(140 * alpha), 0, 0, 0));
            g.DrawString(text, font, shade, new RectangleF(x + 2, y + 3, width, 400), format);
        }

        using var brush = new SolidBrush(Color.FromArgb((int)(color.A * Math.Clamp(alpha, 0, 1)), color));
        g.DrawString(text, font, brush, rect, format);
    }

    private static void DrawCentered(Graphics g, string text, float size, FontStyle style, Color color, float y, double alpha) =>
        DrawText(g, text, size, style, color, 0, y + (float)(14 * (1 - alpha)), alpha, Width, center: true, shadow: true);

    /// <summary>The first share of the words, as if they were being spoken.</summary>
    private static string Words(string text, double progress)
    {
        var words = text.Split(' ');
        var count = (int)Math.Ceiling(words.Length * Math.Clamp(progress, 0, 1));
        return string.Join(' ', words.Take(count));
    }

    /// <summary>The first share of the characters, for text being pasted.</summary>
    private static string Typed(string text, double progress) => text[..(int)Math.Round(text.Length * Math.Clamp(progress, 0, 1))];

    private static double Ease(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return 1 - Math.Pow(1 - x, 3);
    }
}
