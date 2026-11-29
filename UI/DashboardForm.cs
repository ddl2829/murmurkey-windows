using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Services;

namespace WindowsPtt.UI;

public sealed class DashboardForm : Form
{
    private static readonly Color Canvas = Color.FromArgb(247, 246, 240);
    private static readonly Color Surface = Color.FromArgb(255, 255, 252);
    private static readonly Color Ink = Color.FromArgb(40, 46, 43);
    private static readonly Color Forest = Color.FromArgb(34, 82, 62);
    private static readonly Color Muted = Color.FromArgb(91, 108, 98);
    private static readonly Color Sage = Color.FromArgb(229, 239, 231);
    private static readonly Color Border = Color.FromArgb(198, 211, 201);

    private readonly DictationHistory _history;
    private readonly TableLayoutPanel _workspace;
    private readonly TableLayoutPanel _layout;
    private readonly Label _tagline;
    private readonly Panel _historySurface;
    private readonly TableLayoutPanel _transcriptPane;
    private readonly Label _resultCount;
    private readonly Label _status;
    private readonly Panel _statusBand;
    private readonly Panel _statusIndicator;
    private readonly System.Windows.Forms.Timer _pulseTimer = new() { Interval = 50 };
    private readonly System.Windows.Forms.Timer _feedbackTimer = new() { Interval = 3000 };
    private AppActivity _activity = AppActivity.Ready;
    private float _pulsePhase;
    private string _hotkeyDisplay = "your shortcut";
    private readonly Label _wordsValue;
    private readonly Label _savedValue;
    private readonly Label _dictationsValue;
    private readonly Label _historyEmpty;
    private readonly Label _detailHeader;
    private readonly Label _detailMetadata;
    private readonly Label _feedback;
    private readonly TextBox _search;
    private readonly ListBox _results;
    private readonly TextBox _detail;
    private readonly Button _clearSearch;
    private readonly Button _copy;
    private readonly Button _clearHistory;
    private readonly Font _rowMetaFont = new("Segoe UI", 9, FontStyle.Bold);
    private readonly Font _rowPreviewFont = new("Segoe UI", 9);
    private readonly Action<Exception> _onError;

    public DashboardForm(DictationHistory history, Action settings, Action<Exception> onError)
    {
        _history = history;
        _onError = onError;
        Text = "MurmurKey • Your voice, in flow";
        Icon = AppIconLoader.LoadTrayIcon();
        BackColor = Canvas;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1000, 860);
        MinimumSize = new Size(720, 700);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 18, 22, 18),
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Canvas
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 50, 30, 60, 90, 30, 42 })
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        Controls.Add(layout);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        header.Controls.Add(Label("MurmurKey", 24, FontStyle.Bold, Forest), 0, 0);
        header.Controls.Add(Button("&Settings", (_, _) => settings()), 1, 0);
        layout.Controls.Add(header, 0, 0);
        _tagline = Label("Your voice, in flow.", 13, FontStyle.Regular, Muted);
        layout.Controls.Add(_tagline, 0, 1);

        _status = Label("Ready", 10, FontStyle.Bold, Forest);
        _status.BackColor = Sage;
        _status.Padding = new Padding(4, 4, 12, 4);
        _status.AccessibleName = "Application status";
        _status.AccessibleRole = AccessibleRole.StatusBar;
        _status.LiveSetting = System.Windows.Forms.Automation.AutomationLiveSetting.Polite;
        _status.AccessibleDescription = "Current recording and transcription status.";
        // A state dot beside the status text: steady for most states, gently pulsing while listening.
        _statusIndicator = new Panel { Dock = DockStyle.Left, Width = 34, BackColor = Sage, AccessibleRole = AccessibleRole.None };
        _statusIndicator.Paint += PaintStatusIndicator;
        _statusBand = new Panel { Dock = DockStyle.Fill, BackColor = Sage, Margin = new Padding(0) };
        _statusBand.Controls.Add(_status);
        _statusBand.Controls.Add(_statusIndicator);
        layout.Controls.Add(_statusBand, 0, 2);
        _pulseTimer.Tick += (_, _) =>
        {
            _pulsePhase = (_pulsePhase + 0.08f) % 1f;
            _statusIndicator.Invalidate();
        };
        VisibleChanged += (_, _) => UpdatePulse();

        var wordsCard = CreateStatCard("WORDS DICTATED");
        var savedCard = CreateStatCard("TIME SAVED");
        var dictationsCard = CreateStatCard("DICTATIONS");
        _wordsValue = wordsCard.Value;
        _savedValue = savedCard.Value;
        _dictationsValue = dictationsCard.Value;
        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Canvas };
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (var i = 0; i < 3; i++)
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        stats.Controls.Add(wordsCard.Panel, 0, 0);
        stats.Controls.Add(savedCard.Panel, 1, 0);
        stats.Controls.Add(dictationsCard.Panel, 2, 0);
        layout.Controls.Add(stats, 0, 3);

        var historyHeading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        historyHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        historyHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        historyHeading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        historyHeading.Controls.Add(Label("RECENT DICTATIONS", 10, FontStyle.Bold, Forest), 0, 0);
        _resultCount = Label("Latest 500 on this device", 9, FontStyle.Regular, Muted);
        _resultCount.TextAlign = ContentAlignment.MiddleRight;
        historyHeading.Controls.Add(_resultCount, 1, 0);
        layout.Controls.Add(historyHeading, 0, 4);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Canvas };
        searchRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        _search = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Search your dictations",
            AccessibleName = "Search dictations",
            AccessibleDescription = "Filter saved dictations by transcript text.",
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Surface,
            ForeColor = Ink,
            Margin = new Padding(0, 2, 8, 2),
            TabIndex = 0
        };
        _search.TextChanged += (_, _) => RefreshResults();
        searchRow.Controls.Add(_search, 0, 0);
        _clearSearch = Button("Clear", (_, _) => ClearSearch());
        _clearSearch.AccessibleName = "Clear search";
        _clearSearch.Enabled = false;
        searchRow.Controls.Add(_clearSearch, 1, 0);
        layout.Controls.Add(searchRow, 0, 5);

        _historySurface = new Panel { Dock = DockStyle.Fill, BackColor = Surface, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };
        _results = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Surface,
            ForeColor = Ink,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 64,
            DisplayMember = nameof(HistoryRow.Caption),
            AccessibleName = "Dictation history",
            AccessibleDescription = "Use the arrow keys to review saved dictations. The selected item appears in the transcript area.",
            TabIndex = 1
        };
        _results.DrawItem += DrawResult;
        _results.SelectedIndexChanged += (_, _) => ShowSelection();
        _historyEmpty = Label("", 11, FontStyle.Regular, Muted);
        _historyEmpty.TextAlign = ContentAlignment.MiddleCenter;
        _historyEmpty.Padding = new Padding(24, 12, 24, 12);
        _historyEmpty.BackColor = Surface;
        _historyEmpty.AccessibleName = "History search results";
        _historySurface.Controls.Add(_results);
        _historySurface.Controls.Add(_historyEmpty);
        _workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, BackColor = Canvas };
        _workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        _workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        _workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _transcriptPane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(14, 0, 0, 0), BackColor = Canvas };
        _transcriptPane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _transcriptPane.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        _transcriptPane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _transcriptPane.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        _workspace.Controls.Add(_historySurface, 0, 0);
        _workspace.Controls.Add(_transcriptPane, 1, 0);
        layout.Controls.Add(_workspace, 0, 6);

        var detailHeading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        detailHeading.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        detailHeading.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        _detailHeader = Label("TRANSCRIPT", 10, FontStyle.Bold, Forest);
        _detailMetadata = Label("Select a dictation to read the full transcript.", 9, FontStyle.Regular, Muted);
        _detailMetadata.AccessibleName = "Transcript metadata";
        detailHeading.Controls.Add(_detailHeader, 0, 0);
        detailHeading.Controls.Add(_detailMetadata, 0, 1);
        _transcriptPane.Controls.Add(detailHeading, 0, 0);

        _detail = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BackColor = Surface,
            ForeColor = Ink,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = "Full transcript",
            AccessibleDescription = "The complete text of the selected dictation. You can use Ctrl+C to copy selected text.",
            TabIndex = 2,
            Margin = new Padding(0)
        };
        _transcriptPane.Controls.Add(_detail, 0, 1);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 0),
            Margin = new Padding(0),
            BackColor = Canvas,
            TabIndex = 3
        };
        _copy = Button("&Copy transcript", (_, _) => CopySelection(), primary: true);
        _copy.Enabled = false;
        actions.Controls.Add(_copy);
        _clearHistory = Button("C&lear history", (_, _) => ClearHistory());
        actions.Controls.Add(_clearHistory);
        _feedback = Label("", 9, FontStyle.Regular, Forest);
        _feedback.AutoSize = true;
        _feedback.Margin = new Padding(12, 9, 0, 0);
        _feedback.AccessibleName = "Action feedback";
        actions.Controls.Add(_feedback);
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            _feedback.Text = "";
        };
        _transcriptPane.Controls.Add(actions, 0, 2);

        var footnote = Label("Estimate: 40 wpm typing minus recording + processing. Totals cover saved history.", 9, FontStyle.Regular, Muted);
        footnote.AccessibleDescription = "Time saved is an estimate based on typing at 40 words per minute minus dictation time.";
        layout.Controls.Add(footnote, 0, 7);
        Resize += (_, _) => ArrangeWorkspace();
        ArrangeWorkspace();
        RefreshResults();
        Shown += (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            Location = new Point(Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            UpdateRowHeight();
        };
        DpiChanged += (_, _) => { UpdateRowHeight(); ArrangeWorkspace(); };
    }

    private void UpdateRowHeight() => _results.ItemHeight = (int)Math.Round(64 * DeviceDpi / 96d);

    private void ArrangeWorkspace()
    {
        var scale = DeviceDpi / 96f;
        var compact = ClientSize.Height < 760 * scale;
        var rowHeights = compact ? new[] { 50, 0, 48, 82, 26, 36 } : new[] { 50, 30, 60, 90, 30, 42 };
        _layout.SuspendLayout();
        for (var index = 0; index < rowHeights.Length; index++)
            _layout.RowStyles[index].Height = rowHeights[index] * scale;
        _layout.RowStyles[7].Height = (compact ? 36 : 44) * scale;
        _tagline.Visible = !compact;
        _layout.ResumeLayout();
        var stacked = ClientSize.Width < 900 * scale;
        if (_workspace.ColumnCount == (stacked ? 1 : 2)) return;
        _workspace.SuspendLayout();
        _workspace.Controls.Remove(_transcriptPane);
        _workspace.ColumnStyles.Clear();
        _workspace.RowStyles.Clear();
        _workspace.ColumnCount = stacked ? 1 : 2;
        _workspace.RowCount = stacked ? 2 : 1;
        _workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, stacked ? 100 : 48));
        if (!stacked) _workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        _workspace.RowStyles.Add(new RowStyle(SizeType.Percent, stacked ? 45 : 100));
        if (stacked) _workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        _transcriptPane.Margin = stacked ? new Padding(0, 8, 0, 0) : new Padding(14, 0, 0, 0);
        _workspace.Controls.Add(_transcriptPane, stacked ? 0 : 1, stacked ? 1 : 0);
        _workspace.ResumeLayout();
    }

    public void SetStatus(string status, AppActivity activity)
    {
        _status.Text = status;
        _status.AccessibleDescription = status;
        _activity = activity;
        var (back, fore) = ActivityPalette.Band(activity);
        _statusBand.BackColor = _status.BackColor = _statusIndicator.BackColor = back;
        _status.ForeColor = fore;
        _pulsePhase = 0;
        UpdatePulse();
        _statusIndicator.Invalidate();
    }

    /// <summary>Name of the push-to-talk shortcut, used in guidance text.</summary>
    public void SetHotkey(string hotkeyDisplay)
    {
        _hotkeyDisplay = hotkeyDisplay;
        if (_history.Items.Count == 0 && _history.LoadError is null) RefreshResults();
    }

    private void UpdatePulse()
    {
        var animate = _activity == AppActivity.Listening && Visible && AnimationsEnabled();
        if (animate) _pulseTimer.Start();
        else _pulseTimer.Stop();
    }

    // Honors Windows Settings > Accessibility > Visual effects > Animation effects.
    private static bool AnimationsEnabled()
    {
        var enabled = true;
        return !SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, ref enabled, 0) || enabled;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint param, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] ref bool value, uint winIni);

    private void PaintStatusIndicator(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var scale = _statusIndicator.DeviceDpi / 96f;
        var diameter = 10 * scale;
        var center = new PointF(_statusIndicator.Width / 2f + 4 * scale, _statusIndicator.Height / 2f);
        var color = ActivityPalette.Badge(_activity);
        if (_pulseTimer.Enabled)
        {
            // Expanding ring that fades out, like a soft "on air" light.
            var ring = diameter * (1 + _pulsePhase * 1.2f);
            using var halo = new SolidBrush(Color.FromArgb((int)(110 * (1 - _pulsePhase)), color));
            e.Graphics.FillEllipse(halo, center.X - ring / 2, center.Y - ring / 2, ring, ring);
        }

        using var dot = new SolidBrush(color);
        e.Graphics.FillEllipse(dot, center.X - diameter / 2, center.Y - diameter / 2, diameter, diameter);
    }

    public void RefreshResults(bool selectLatest = false)
    {
        var selected = (_results.SelectedItem as HistoryRow)?.Result;
        var items = _history.Items;
        var matches = items.Where(x => x.Text.Contains(_search.Text, StringComparison.CurrentCultureIgnoreCase)).ToArray();

        _results.BeginUpdate();
        _results.Items.Clear();
        foreach (var item in matches)
            _results.Items.Add(new HistoryRow(item));
        _results.EndUpdate();

        _wordsValue.Text = items.Sum(x => x.Words).ToString("N0");
        var savedMinutes = TimeSpan.FromSeconds(items.Sum(x => x.SavedSeconds)).TotalMinutes;
        _savedValue.Text = savedMinutes > 0 ? $"{savedMinutes:N1} min" : "0 min";
        _dictationsValue.Text = items.Count.ToString("N0");
        _clearHistory.Enabled = items.Count > 0 || _history.LoadError is not null;
        _clearSearch.Enabled = _search.TextLength > 0;
        _resultCount.Text = _search.TextLength > 0 ? $"{matches.Length:N0} of {items.Count:N0} dictations" : $"{items.Count:N0} saved on this device";

        if (matches.Length > 0)
        {
            _historyEmpty.Visible = false;
            _results.Visible = true;
            var selectedIndex = selectLatest && _search.TextLength == 0 ? 0
                : selected is null ? -1 : Array.FindIndex(matches, item => ReferenceEquals(item, selected));
            _results.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
            return;
        }

        _results.Visible = false;
        _historyEmpty.Visible = true;
        _detail.Text = "";
        _copy.Enabled = false;
        _feedback.Text = "";
        if (_history.LoadError is not null)
        {
            _historyEmpty.Text = "History needs attention.\r\nYour original file has been preserved.";
            _detailHeader.Text = "HISTORY UNAVAILABLE";
            _detailMetadata.Text = "Repair history.json or clear history to start again.";
        }
        else if (items.Count == 0)
        {
            _historyEmpty.Text = $"No dictations yet.\r\nClick into any text field, hold {_hotkeyDisplay}, and speak.";
            _detailHeader.Text = "READY FOR YOUR FIRST DICTATION";
            _detailMetadata.Text = "Your full transcript will appear here.";
        }
        else
        {
            _historyEmpty.Text = "No dictations match this search.\r\nTry a different phrase or clear the search.";
            _detailHeader.Text = "NO TRANSCRIPT SELECTED";
            _detailMetadata.Text = $"{items.Count:N0} saved dictations are available.";
        }
    }

    private void DrawResult(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count)
        {
            e.DrawBackground();
            return;
        }

        var row = (HistoryRow)_results.Items[e.Index]!;
        var isSelected = (e.State & DrawItemState.Selected) != 0;
        var background = isSelected ? Forest : Surface;
        var foreground = isSelected ? Color.White : Ink;
        var secondary = isSelected ? Color.FromArgb(223, 237, 227) : Muted;
        using (var brush = new SolidBrush(background))
            e.Graphics.FillRectangle(brush, e.Bounds);

        int Scale(int value) => (int)Math.Round(value * _results.DeviceDpi / 96d);
        var inset = Scale(12);
        var split = e.Bounds.Left + e.Bounds.Width / 2;
        var left = new Rectangle(e.Bounds.Left + inset, e.Bounds.Top + Scale(5), split - e.Bounds.Left - inset - Scale(4), Scale(19));
        var right = new Rectangle(split, e.Bounds.Top + Scale(5), e.Bounds.Right - split - inset, Scale(19));
        var preview = new Rectangle(e.Bounds.Left + inset, e.Bounds.Top + Scale(27), e.Bounds.Width - inset * 2, Scale(23));
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, row.DateLabel, _rowMetaFont, left, secondary, flags);
        var delivery = !row.Result.Pasted && !isSelected ? Color.FromArgb(150, 80, 20) : secondary;
        TextRenderer.DrawText(e.Graphics, row.CountAndDelivery, _rowMetaFont, right, delivery, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(e.Graphics, row.Preview, _rowPreviewFont, preview, foreground, flags);

        if (isSelected && (e.State & DrawItemState.Focus) != 0)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -3, -3), Color.White, Forest);
        else if (!isSelected)
        {
            using var pen = new Pen(Border);
            e.Graphics.DrawLine(pen, e.Bounds.Left + inset, e.Bounds.Bottom - 1, e.Bounds.Right - inset, e.Bounds.Bottom - 1);
        }
    }

    private void ShowSelection()
    {
        if (_results.SelectedItem is not HistoryRow row)
            return;

        _detailHeader.Text = "TRANSCRIPT";
        _detailMetadata.Text = row.DetailMetadata;
        _detail.Text = row.Result.Text;
        _copy.Enabled = true;
        _feedback.Text = "";
    }

    private void ClearSearch()
    {
        _search.Clear();
        _search.Focus();
    }

    private void CopySelection()
    {
        if (_results.SelectedItem is not HistoryRow row)
            return;

        try
        {
            Clipboard.SetText(row.Result.Text);
            _feedback.Text = "✓ Copied to clipboard";
            _feedbackTimer.Stop();
            _feedbackTimer.Start();
        }
        catch (Exception ex)
        {
            _onError(ex);
        }
    }

    private void ClearHistory()
    {
        if (MessageBox.Show(this, "Delete all saved dictations and reset these totals? This cannot be undone.\n\nDiagnostic logs are kept separately and may also contain dictated text; delete them from the Logs folder if needed.", "Clear history", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        try
        {
            _history.Clear();
            RefreshResults();
            _feedback.Text = "✓ History cleared";
            _feedbackTimer.Stop();
            _feedbackTimer.Start();
            SetStatus("History cleared. Ready for your next dictation.", AppActivity.Ready);
        }
        catch (Exception ex)
        {
            _onError(ex);
        }
    }

    private static (Panel Panel, Label Value) CreateStatCard(string title)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(3, 4, 3, 4),
            Padding = new Padding(12, 7, 8, 6),
            BackColor = Surface,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleRole = AccessibleRole.Grouping,
            AccessibleName = title
        };
        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 57));
        var caption = Label(title, 8.5f, FontStyle.Bold, Muted);
        var value = Label("0", 18, FontStyle.Bold, Forest);
        value.AccessibleName = title;
        panel.Controls.Add(content);
        content.Controls.Add(caption, 0, 0);
        content.Controls.Add(value, 0, 1);
        return (panel, value);
    }

    private static Label Label(string text, float size, FontStyle style = FontStyle.Regular, Color? color = null) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", size, style),
        ForeColor = color ?? Ink,
        Margin = new Padding(0),
        UseMnemonic = false
    };

    private static Button Button(string text, EventHandler click, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 36,
            MinimumSize = new Size(82, 34),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            BackColor = primary ? Forest : Surface,
            ForeColor = primary ? Color.White : Forest,
            Padding = new Padding(10, 2, 10, 2),
            Cursor = Cursors.Hand,
            AccessibleRole = AccessibleRole.PushButton,
            Margin = new Padding(0, 0, 10, 0)
        };
        button.FlatAppearance.BorderColor = primary ? Forest : Border;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(42, 96, 73) : Sage;
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(26, 66, 49) : Color.FromArgb(218, 232, 220);
        if (primary)
        {
            // Windows draws disabled flat-button text in gray, which disappears on the dark fill.
            button.EnabledChanged += (_, _) =>
            {
                button.BackColor = button.Enabled ? Forest : Sage;
                button.FlatAppearance.BorderColor = button.Enabled ? Forest : Border;
            };
        }

        button.Click += click;
        return button;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pulseTimer.Dispose();
            _feedbackTimer.Dispose();
            _rowMetaFont.Dispose();
            _rowPreviewFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record HistoryRow(DictationResult Result)
    {
        public string DateLabel
        {
            get
            {
                var local = Result.CreatedAt.ToLocalTime();
                var days = (DateTime.Today - local.Date).Days;
                return days switch
                {
                    0 => $"Today  {local:h:mm tt}",
                    1 => $"Yesterday  {local:h:mm tt}",
                    _ => local.ToString("MMM d, yyyy  h:mm tt")
                };
            }
        }
        public string CountAndDelivery => $"{Result.Words:N0} {(Result.Words == 1 ? "word" : "words")}  ·  {(Result.Pasted ? "Paste sent" : "Not pasted")}";
        public string Preview => Result.Text.ReplaceLineEndings(" ").Trim();
        public string Caption => $"{DateLabel}; {CountAndDelivery}; {Preview}";
        public string DetailMetadata => $"{Result.CreatedAt.ToLocalTime():MMM d, yyyy  h:mm tt zzz}  ·  {Result.Words:N0} words  ·  {Result.ElapsedSeconds:N1} s  ·  {(Result.Pasted ? "Paste sent" : "Not pasted")}";
    }
}

