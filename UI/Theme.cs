using System.Drawing;
using System.Windows.Forms;

namespace WindowsPtt.UI;

/// <summary>
/// Shared colors, fonts, and control styling for MurmurKey's windows: cool slate neutrals with
/// the cyan accent of the app icon.
/// </summary>
internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(243, 245, 248);
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = Color.FromArgb(27, 36, 48);
    public static readonly Color Muted = Color.FromArgb(94, 107, 122);
    public static readonly Color Border = Color.FromArgb(214, 220, 228);
    public static readonly Color Accent = Color.FromArgb(14, 116, 144);
    public static readonly Color AccentHover = Color.FromArgb(11, 101, 126);
    public static readonly Color AccentPressed = Color.FromArgb(9, 84, 105);
    public static readonly Color AccentSoft = Color.FromArgb(226, 242, 246);
    public static readonly Color AccentSoftPressed = Color.FromArgb(206, 232, 239);
    public static readonly Color Warning = Color.FromArgb(166, 84, 10);

    public const string FontFamily = "Segoe UI";
    public const string SemiboldFamily = "Segoe UI Semibold";

    public static Font Regular(float size) => new(FontFamily, size);

    public static Font Semibold(float size) => new(SemiboldFamily, size);

    /// <summary>A flat button; buttons are a fixed height so they line up with each other.</summary>
    public static Button Button(string text, bool primary = false, int height = 34)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = false,
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            Font = Semibold(9.5f),
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
            AccessibleRole = AccessibleRole.PushButton
        };
        var textWidth = TextRenderer.MeasureText(text.Replace("&", string.Empty), button.Font).Width;
        button.Size = new Size(Math.Max(88, textWidth + 32), height);
        button.FlatAppearance.BorderSize = 1;
        ApplyButtonColors(button, primary);
        if (primary)
        {
            // Windows draws disabled flat-button text in gray, which disappears on the dark fill.
            button.EnabledChanged += (_, _) => ApplyButtonColors(button, primary: true);
        }

        return button;
    }

    /// <summary>Shows a multiline text box's vertical scroll bar only when its text overflows.</summary>
    public static void ScrollBarsWhenNeeded(TextBox textBox)
    {
        void Update()
        {
            var width = Math.Max(1, textBox.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
            var needed = TextRenderer.MeasureText(textBox.Text + "\nA", textBox.Font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
            var bars = needed > textBox.ClientSize.Height ? ScrollBars.Vertical : ScrollBars.None;
            if (textBox.ScrollBars != bars) textBox.ScrollBars = bars;
        }

        textBox.ScrollBars = ScrollBars.None;
        textBox.TextChanged += (_, _) => Update();
        textBox.SizeChanged += (_, _) => Update();
        textBox.HandleCreated += (_, _) => Update();
    }

    public static void ApplyButtonColors(Button button, bool primary)
    {
        if (primary)
        {
            var enabled = button.Enabled;
            button.BackColor = enabled ? Accent : Border;
            button.ForeColor = enabled ? Color.White : Muted;
            button.FlatAppearance.BorderColor = enabled ? Accent : Border;
            button.FlatAppearance.MouseOverBackColor = AccentHover;
            button.FlatAppearance.MouseDownBackColor = AccentPressed;
        }
        else
        {
            button.BackColor = Surface;
            button.ForeColor = Ink;
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.MouseOverBackColor = AccentSoft;
            button.FlatAppearance.MouseDownBackColor = AccentSoftPressed;
        }
    }
}

/// <summary>A label that draws its text flush with its bounds, so large and small text share a left edge.</summary>
internal sealed class FlushLabel : Label
{
    public FlushLabel(string text, Font font, Color color)
    {
        Text = text;
        Font = font;
        ForeColor = color;
        AutoSize = false;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        UseMnemonic = false;
        TextAlign = ContentAlignment.MiddleLeft;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        flags |= TextAlign switch
        {
            ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => TextFormatFlags.Top,
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
            _ => TextFormatFlags.VerticalCenter
        };
        flags |= TextAlign switch
        {
            ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
            ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
            _ => TextFormatFlags.Left
        };
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Muted, flags);
    }
}

/// <summary>A fixed-width label that wraps its text flush with its left edge and grows to fit it.</summary>
internal sealed class WrapLabel : Label
{
    private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;

    public WrapLabel(string text, Font font, Color color, int width)
    {
        AutoSize = false;
        UseMnemonic = false;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        Font = font;
        ForeColor = color;
        Text = text;
        Width = width;
        FitHeight();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font, new Size(Math.Max(1, Width), int.MaxValue), Flags);
        return new Size(Width, size.Height);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        FitHeight();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        FitHeight();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitHeight();
    }

    private void FitHeight()
    {
        var height = GetPreferredSize(Size.Empty).Height;
        if (Height != height) Height = height;
    }

    protected override void OnPaint(PaintEventArgs e) =>
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, Flags);
}

/// <summary>A flat tab: muted text, or accent text over a 3 px underline when selected.</summary>
internal sealed class TabButton : Button
{
    private bool _selected;

    public TabButton(string text)
    {
        Text = text;
        Font = Theme.Semibold(10.5f);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = Theme.Canvas;
        FlatAppearance.MouseDownBackColor = Theme.Canvas;
        BackColor = Theme.Canvas;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        AutoSize = false;
        Size = new Size(TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding).Width, 36);
        Margin = Padding.Empty;
        AccessibleRole = AccessibleRole.PageTab;
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            AccessibleDescription = value ? "Selected" : null;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var underline = (int)Math.Round(3 * DeviceDpi / 96d);
        var color = _selected ? Theme.Accent : ClientRectangle.Contains(PointToClient(Cursor.Position)) ? Theme.Ink : Theme.Muted;
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height - underline), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        if (_selected)
        {
            using var brush = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(brush, 0, Height - underline, Width, underline);
        }

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(0, 0, Width, Height - underline));
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }
}

/// <summary>A section title with a divider line under it.</summary>
internal sealed class SectionHeading : Label
{
    public SectionHeading(string text, int width)
    {
        Text = text;
        Font = Theme.Semibold(11.5f);
        ForeColor = Theme.Ink;
        AutoSize = false;
        UseMnemonic = false;
        Size = new Size(width, 34);
        Margin = Padding.Empty;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var lineY = Height - 1;
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, lineY - 6), ForeColor,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.Bottom | TextFormatFlags.Left);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, 0, lineY, Width, lineY);
    }
}

/// <summary>A panel with a thin one-pixel border in the theme color.</summary>
internal class BorderPanel : Panel
{
    public BorderPanel()
    {
        BackColor = Theme.Surface;
        Padding = new Padding(1);
        Margin = Padding.Empty;
        Dock = DockStyle.Fill;
        ResizeRedraw = true;
        DoubleBuffered = true;
    }

    public Color BorderColor { get; set; } = Theme.Border;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>A bordered field that holds a borderless single-line text box centered vertically.</summary>
internal sealed class InputShell : BorderPanel
{
    private readonly TextBox _input;

    public InputShell(TextBox input)
    {
        _input = input;
        input.BorderStyle = BorderStyle.None;
        input.BackColor = Theme.Surface;
        input.ForeColor = Theme.Ink;
        input.Margin = Padding.Empty;
        Controls.Add(input);
        Cursor = Cursors.IBeam;
        Click += (_, _) => input.Focus();
        input.GotFocus += (_, _) => { BorderColor = Theme.Accent; Invalidate(); };
        input.LostFocus += (_, _) => { BorderColor = Theme.Border; Invalidate(); };
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        // Layout runs from the base constructor before the text box is assigned.
        if (_input is null) return;
        var inset = (int)Math.Round(10 * DeviceDpi / 96d);
        _input.SetBounds(inset, (Height - _input.Height) / 2, Math.Max(0, Width - inset * 2), _input.Height);
    }
}
