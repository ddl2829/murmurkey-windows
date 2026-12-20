using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WindowsPtt.Interop;

namespace WindowsPtt.UI;

/// <summary>
/// A small always-on-top panel near the bottom of the screen showing what MurmurKey is doing and
/// the text recognized so far. It never takes focus, ignores the mouse, and is left out of
/// screenshots so it cannot cover the window being captured.
/// </summary>
public sealed class TranscriptionOverlay : Form
{
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int PreviewCharacters = 180;

    private static readonly Color Background = Theme.Navy;
    private static readonly Color Title = Color.FromArgb(241, 245, 249);
    private static readonly Color Hint = Theme.OnNavyMuted;
    private static readonly Color PreviewText = Color.FromArgb(226, 232, 240);

    private readonly Font _titleFont = new("Segoe UI", 10.5f, FontStyle.Bold);
    private readonly Font _hintFont = new("Segoe UI", 9f);
    private readonly Font _previewFont = new("Segoe UI", 11f);
    private readonly System.Windows.Forms.Timer _flashTimer = new();
    private AppActivity _activity = AppActivity.Listening;
    private string _title = string.Empty;
    private string _hint = string.Empty;
    private string _preview = string.Empty;
    private string? _flash;

    public TranscriptionOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Background;
        Opacity = 0.94;
        DoubleBuffered = true;
        Text = "MurmurKey overlay";
        AccessibleName = "MurmurKey dictation status";
        _flashTimer.Tick += (_, _) =>
        {
            _flashTimer.Stop();
            _flash = null;
            Invalidate();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    public void ShowState(AppActivity activity, string title, string hint)
    {
        _activity = activity;
        _title = title;
        _hint = hint;
        if (!Visible)
        {
            _preview = string.Empty;
            _flash = null;
        }

        LayoutAndShow();
    }

    public void SetPreview(string text)
    {
        _preview = text.Length <= PreviewCharacters ? text : "…" + text[^PreviewCharacters..].TrimStart();
        if (Visible)
        {
            LayoutAndShow();
        }
    }

    /// <summary>Replaces the hint line briefly, e.g. to confirm a screenshot.</summary>
    public void Flash(string message)
    {
        _flash = message;
        _flashTimer.Stop();
        _flashTimer.Interval = 1600;
        _flashTimer.Start();
        Invalidate();
    }

    public void HideOverlay()
    {
        _flashTimer.Stop();
        _flash = null;
        _preview = string.Empty;
        Hide();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        var corner = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
    }

    private int Scale(int value) => (int)Math.Round(value * DeviceDpi / 96d);

    private void LayoutAndShow()
    {
        var screen = Screen.FromHandle(NativeMethods.GetForegroundWindow()).WorkingArea;
        var width = Math.Min(Scale(560), screen.Width - Scale(32));
        var textWidth = width - Scale(56);
        var height = Scale(58);
        if (_preview.Length > 0)
        {
            var measured = TextRenderer.MeasureText(_preview, _previewFont, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            height += Math.Min(measured.Height, _previewFont.Height * 3) + Scale(8);
        }

        Bounds = new Rectangle(screen.Left + (screen.Width - width) / 2, screen.Bottom - height - Scale(40), width, height);
        if (!Visible)
        {
            Show();
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // The app icon's voice bars, in the state's color, beside the title.
        var glyph = Scale(14);
        var left = Scale(18);
        Theme.DrawVoiceBars(graphics, new RectangleF(left, Scale(11), glyph, Scale(18)), ActivityPalette.OnNavy(_activity));

        var textLeft = left + glyph + Scale(12);
        var textWidth = ClientSize.Width - textLeft - Scale(18);
        const TextFormatFlags line = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(graphics, _title, _titleFont, new Rectangle(textLeft, Scale(8), textWidth, _titleFont.Height + Scale(2)), Title, line);
        TextRenderer.DrawText(graphics, _flash ?? _hint, _hintFont, new Rectangle(textLeft, Scale(30), textWidth, _hintFont.Height + Scale(2)), _flash is null ? Hint : Title, line);
        if (_preview.Length > 0)
        {
            var top = Scale(58);
            TextRenderer.DrawText(graphics, _preview, _previewFont, new Rectangle(textLeft, top, textWidth, ClientSize.Height - top - Scale(8)), PreviewText,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _flashTimer.Dispose();
            _titleFont.Dispose();
            _hintFont.Dispose();
            _previewFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
