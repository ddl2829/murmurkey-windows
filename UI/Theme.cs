using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WindowsPtt.Interop;

namespace WindowsPtt.UI;

/// <summary>
/// Shared colors, fonts, and control styling for MurmurKey's windows. The brand comes from the app
/// icon: a navy keycap with glowing cyan voice bars on a silver bezel. Buttons and cards are drawn
/// as keycaps, and the navy surfaces carry the voice-bar glyph.
/// </summary>
internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(240, 243, 248);
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = Color.FromArgb(22, 32, 50);
    public static readonly Color Muted = Color.FromArgb(90, 104, 124);
    public static readonly Color Border = Color.FromArgb(212, 219, 229);
    public static readonly Color Accent = Color.FromArgb(14, 116, 144);
    public static readonly Color AccentSoft = Color.FromArgb(226, 242, 246);
    public static readonly Color Warning = Color.FromArgb(166, 84, 10);

    // The icon's keycap: navy face, darker lip, silver bezel, cyan glow.
    public static readonly Color Navy = Color.FromArgb(15, 34, 66);
    public static readonly Color NavyRaised = Color.FromArgb(29, 54, 96);
    public static readonly Color NavyLip = Color.FromArgb(7, 18, 38);
    public static readonly Color OnNavy = Color.FromArgb(241, 245, 249);
    public static readonly Color OnNavyMuted = Color.FromArgb(160, 177, 202);
    public static readonly Color Bezel = Color.FromArgb(196, 207, 222);
    public static readonly Color Glow = Color.FromArgb(34, 211, 238);

    public const string FontFamily = "Segoe UI";
    public const string SemiboldFamily = "Segoe UI Semibold";

    public static Font Regular(float size) => new(FontFamily, size);

    public static Font Semibold(float size) => new(SemiboldFamily, size);

    /// <summary>A keycap button; buttons are a fixed height so they line up with each other.</summary>
    public static KeyButton Button(string text, bool primary = false, int height = 34) =>
        new(text, primary ? KeyStyle.Primary : KeyStyle.Secondary, height);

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

    /// <summary>Paints the window's title bar and border navy (Windows 11; older versions keep their default frame).</summary>
    public static void BrandTitleBar(Form form)
    {
        static int ColorRef(Color color) => color.R | color.G << 8 | color.B << 16;
        form.HandleCreated += (_, _) =>
        {
            var caption = ColorRef(Navy);
            var text = ColorRef(OnNavy);
            NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
            NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_TEXT_COLOR, ref text, sizeof(int));
            NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_BORDER_COLOR, ref caption, sizeof(int));
        };
    }

    /// <summary>
    /// The icon's three voice bars, centered in <paramref name="bounds"/>. Each level from 0 to 1
    /// sets a bar's height; the icon's resting shape is 0.55, 1, 0.55.
    /// </summary>
    public static void DrawVoiceBars(Graphics graphics, RectangleF bounds, Color color, float left = 0.55f, float middle = 1f, float right = 0.55f)
    {
        var state = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var barWidth = bounds.Width / 4.2f;
        var gap = (bounds.Width - barWidth * 3) / 2;
        using var brush = new SolidBrush(color);
        var levels = new[] { left, middle, right };
        for (var i = 0; i < 3; i++)
        {
            var height = Math.Max(barWidth, bounds.Height * Math.Clamp(levels[i], 0, 1));
            var bar = new RectangleF(bounds.X + i * (barWidth + gap), bounds.Y + (bounds.Height - height) / 2, barWidth, height);
            using var path = Rounded(bar, barWidth / 2);
            graphics.FillPath(brush, path);
        }

        graphics.SmoothingMode = state;
    }

    public static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal enum KeyStyle
{
    /// <summary>Navy keycap with light text: the main action on a page.</summary>
    Primary,
    /// <summary>White keycap on a silver lip.</summary>
    Secondary,
    /// <summary>A raised navy keycap for use on navy surfaces.</summary>
    OnNavy
}

/// <summary>
/// A button drawn as a keycap: a rounded face over a darker lip. The face sinks onto the lip while
/// pressed. Disabled keys lie flat.
/// </summary>
internal sealed class KeyButton : Button
{
    private readonly KeyStyle _style;
    private bool _hover;
    private bool _pressed;
    private bool _highlighted;

    public KeyButton(string text, KeyStyle style, int height)
    {
        _style = style;
        Text = text;
        AutoSize = false;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = Theme.Semibold(9.5f);
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
        AccessibleRole = AccessibleRole.PushButton;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        var textWidth = TextRenderer.MeasureText(text.Replace("&", string.Empty), Font).Width;
        Size = new Size(Math.Max(88, textWidth + 32), height);
    }

    /// <summary>Marks the key as waiting for input, such as while a new shortcut is being captured.</summary>
    // Runtime state only; never set from the designer.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Highlighted
    {
        get => _highlighted;
        set
        {
            _highlighted = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // Corners outside the keycap show whatever the key sits on.
        using (var back = new SolidBrush(Parent?.BackColor ?? Theme.Canvas))
        {
            g.FillRectangle(back, ClientRectangle);
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        var lip = Enabled ? (float)Math.Round(3 * scale) : 0;
        var radius = 6 * scale;
        var whole = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        var sink = _pressed ? lip - (float)Math.Round(scale) : 0;
        var face = new RectangleF(whole.X, whole.Y + sink, whole.Width, whole.Height - lip);

        var (faceColor, lipColor, edge, textColor) = Colors();
        if (lip > 0)
        {
            using var lipBrush = new SolidBrush(lipColor);
            using var lipPath = Theme.Rounded(whole, radius);
            g.FillPath(lipBrush, lipPath);
        }

        using (var faceBrush = new SolidBrush(faceColor))
        using (var facePath = Theme.Rounded(face, radius))
        using (var pen = new Pen(edge))
        {
            g.FillPath(faceBrush, facePath);
            g.DrawPath(pen, facePath);
        }

        var textBounds = Rectangle.Round(face);
        TextRenderer.DrawText(g, Text, Font, textBounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | (ShowKeyboardCues ? 0 : TextFormatFlags.HidePrefix));

        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(_style == KeyStyle.Secondary ? Theme.Accent : Theme.Glow, Math.Max(1, scale * 1.5f));
            using var ring = Theme.Rounded(RectangleF.Inflate(face, -3 * scale, -3 * scale), radius - 2 * scale);
            g.DrawPath(focus, ring);
        }
    }

    private (Color Face, Color Lip, Color Edge, Color Text) Colors()
    {
        if (!Enabled)
        {
            return _style == KeyStyle.OnNavy
                ? (Theme.Navy, Theme.Navy, Theme.NavyRaised, Theme.OnNavyMuted)
                : (Theme.Canvas, Theme.Canvas, Theme.Border, Theme.Muted);
        }

        return _style switch
        {
            KeyStyle.Primary => (_hover ? Theme.NavyRaised : Theme.Navy, Theme.NavyLip, _hover ? Theme.NavyRaised : Theme.Navy, Theme.OnNavy),
            KeyStyle.OnNavy => (_hover ? Color.FromArgb(42, 71, 118) : Theme.NavyRaised, Theme.NavyLip, Color.FromArgb(52, 82, 130), Theme.OnNavy),
            _ when _highlighted => (Theme.AccentSoft, Theme.Accent, Theme.Accent, Theme.Ink),
            _ => (_hover ? Color.FromArgb(246, 250, 252) : Theme.Surface, Theme.Bezel, _hover ? Theme.Accent : Theme.Border, Theme.Ink)
        };
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs kevent)
    {
        base.OnKeyDown(kevent);
        if (kevent.KeyCode == Keys.Space)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs kevent)
    {
        base.OnKeyUp(kevent);
        _pressed = false;
        Invalidate();
    }
}

/// <summary>A white card drawn as a keycap: rounded, with a silver lip along its bottom edge.</summary>
internal sealed class KeycapCard : Panel
{
    public KeycapCard()
    {
        BackColor = Theme.Surface;
        Margin = Padding.Empty;
        Dock = DockStyle.Fill;
        ResizeRedraw = true;
        DoubleBuffered = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var back = new SolidBrush(Parent?.BackColor ?? Theme.Canvas))
        {
            g.FillRectangle(back, ClientRectangle);
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        var radius = 8 * scale;
        var lip = (float)Math.Round(3 * scale);
        var whole = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        var face = new RectangleF(whole.X, whole.Y, whole.Width, whole.Height - lip);
        using (var lipBrush = new SolidBrush(Theme.Bezel))
        using (var lipPath = Theme.Rounded(whole, radius))
        {
            g.FillPath(lipBrush, lipPath);
        }

        using var faceBrush = new SolidBrush(Theme.Surface);
        using var facePath = Theme.Rounded(face, radius);
        using var pen = new Pen(Theme.Border);
        g.FillPath(faceBrush, facePath);
        g.DrawPath(pen, facePath);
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

/// <summary>A tab drawn as a small navy keycap when selected, or as muted text otherwise.</summary>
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
        Size = new Size(TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 36, 36);
        Margin = Padding.Empty;
        AccessibleRole = AccessibleRole.PageTab;
    }

    // Runtime state only; never set from the designer.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
        var g = e.Graphics;
        g.Clear(BackColor);
        var scale = DeviceDpi / 96f;
        var lip = (float)Math.Round(3 * scale);
        var whole = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        var face = new RectangleF(whole.X, whole.Y, whole.Width, whole.Height - lip);
        var hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (_selected)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var lipBrush = new SolidBrush(Theme.NavyLip);
            using var lipPath = Theme.Rounded(whole, 6 * scale);
            g.FillPath(lipBrush, lipPath);
            using var faceBrush = new SolidBrush(Theme.Navy);
            using var facePath = Theme.Rounded(face, 6 * scale);
            g.FillPath(faceBrush, facePath);
        }

        var color = _selected ? Theme.OnNavy : hover ? Theme.Ink : Theme.Muted;
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(face), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(_selected ? Theme.Glow : Theme.Accent, Math.Max(1, 1.5f * scale));
            using var ring = Theme.Rounded(RectangleF.Inflate(face, -3 * scale, -3 * scale), 4 * scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawPath(focus, ring);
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

/// <summary>A section title over a divider line that starts with a short cyan mark.</summary>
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
        var scale = DeviceDpi / 96f;
        var mark = (int)Math.Round(3 * scale);
        using var glow = new SolidBrush(Theme.Glow);
        e.Graphics.FillRectangle(glow, 0, Height - mark, (int)Math.Round(28 * scale), mark);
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

    // Runtime state only; never set from the designer.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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
