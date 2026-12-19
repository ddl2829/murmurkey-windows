using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Services;

namespace WindowsPtt.UI;

public sealed class DashboardForm : Form
{
    // Spacing on a 4 px grid, in 96-DPI pixels; fixed row and column sizes are rescaled per monitor.
    private const int Gutter = 24;
    private const int Gap = 16;

    private readonly DictationHistory _history;
    private readonly List<(TableLayoutStyle Style, float Size)> _fixedSizes = new();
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
    private readonly Font _rowMetaFont = Theme.Semibold(9);
    private readonly Font _rowPreviewFont = Theme.Regular(9.5f);
    private readonly Action<Exception> _onError;

    public DashboardForm(DictationHistory history, Action settings, Action<Exception> onError)
    {
        _history = history;
        _onError = onError;
        Text = "MurmurKey • Your voice, in flow";
        Icon = AppIconLoader.LoadTrayIcon();
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        Font = Theme.Regular(10);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1000, 820);
        MinimumSize = new Size(840, 640);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(Gutter, 20, Gutter, Gutter),
            ColumnCount = 1,
            BackColor = Theme.Canvas
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRows(layout, 60, Gap, 48, Gap, 92, Gap + 8, -1);
        Controls.Add(layout);

        // Header: name and tagline on the left, Settings on the right, centered on the pair.
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddRows(header, 36, -1);
        header.Controls.Add(new FlushLabel("MurmurKey", Theme.Semibold(20), Theme.Ink) { TextAlign = ContentAlignment.BottomLeft }, 0, 0);
        header.Controls.Add(new FlushLabel("Your voice, in flow.", Theme.Regular(10.5f), Theme.Muted) { TextAlign = ContentAlignment.TopLeft }, 0, 1);
        var settingsButton = Theme.Button("&Settings");
        settingsButton.Anchor = AnchorStyles.Right;
        settingsButton.Click += (_, _) => settings();
        header.Controls.Add(settingsButton, 1, 0);
        header.SetRowSpan(settingsButton, 2);
        layout.Controls.Add(header, 0, 0);

        _statusBand = new Panel { Dock = DockStyle.Fill, BackColor = Theme.AccentSoft, Margin = Padding.Empty };
        _status = new FlushLabel("Ready", Theme.Semibold(10), Color.FromArgb(11, 85, 104))
        {
            AccessibleName = "Application status",
            AccessibleRole = AccessibleRole.StatusBar,
            LiveSetting = System.Windows.Forms.Automation.AutomationLiveSetting.Polite,
            AccessibleDescription = "Current recording and transcription status."
        };
        // A state dot beside the status text: steady for most states, gently pulsing while listening.
        _statusIndicator = new Panel { Dock = DockStyle.Left, Width = 44, AccessibleRole = AccessibleRole.None };
        _statusIndicator.Paint += PaintStatusIndicator;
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
        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        AddColumn(stats, Gap);
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        AddColumn(stats, Gap);
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        stats.Controls.Add(wordsCard.Panel, 0, 0);
        stats.Controls.Add(savedCard.Panel, 2, 0);
        stats.Controls.Add(dictationsCard.Panel, 4, 0);
        layout.Controls.Add(stats, 0, 4);

        // Workspace: history on the left, the selected transcript on the right. Both columns share
        // one grid, so headings, toolbars, panes, and footers line up across them.
        var workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        AddColumn(workspace, Gutter);
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        AddRows(workspace, 24, 10, 34, 12, -1, 12, 34);
        layout.Controls.Add(workspace, 0, 6);

        var historyHeading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        historyHeading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        historyHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        historyHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        historyHeading.Controls.Add(new FlushLabel("Recent dictations", Theme.Semibold(11), Theme.Ink), 0, 0);
        _resultCount = new FlushLabel("", Theme.Regular(9), Theme.Muted) { TextAlign = ContentAlignment.MiddleRight };
        historyHeading.Controls.Add(_resultCount, 1, 0);
        workspace.Controls.Add(historyHeading, 0, 0);

        _search = new TextBox
        {
            PlaceholderText = "Search your dictations",
            AccessibleName = "Search dictations",
            AccessibleDescription = "Filter saved dictations by transcript text.",
            TabIndex = 0
        };
        _search.TextChanged += (_, _) => RefreshResults();
        _clearSearch = Theme.Button("Clear");
        _clearSearch.AccessibleName = "Clear search";
        _clearSearch.Enabled = false;
        _clearSearch.Dock = DockStyle.Fill;
        _clearSearch.Click += (_, _) => ClearSearch();
        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        searchRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddColumn(searchRow, 8);
        AddColumn(searchRow, 80);
        searchRow.Controls.Add(new InputShell(_search), 0, 0);
        searchRow.Controls.Add(_clearSearch, 2, 0);
        workspace.Controls.Add(searchRow, 0, 2);

        var historySurface = new BorderPanel();
        _results = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Ink,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 64,
            DisplayMember = nameof(HistoryRow.Caption),
            AccessibleName = "Dictation history",
            AccessibleDescription = "Use the arrow keys to review saved dictations. The selected item appears in the transcript area.",
            TabIndex = 1
        };
        _results.DrawItem += DrawResult;
        _results.SelectedIndexChanged += (_, _) => ShowSelection();
        _historyEmpty = new Label
        {
            Dock = DockStyle.Fill,
            Font = Theme.Regular(10),
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(24, 12, 24, 12),
            AccessibleName = "History search results",
            UseMnemonic = false
        };
        historySurface.Controls.Add(_results);
        historySurface.Controls.Add(_historyEmpty);
        workspace.Controls.Add(historySurface, 0, 4);

        var footnote = new FlushLabel("Time saved assumes 40 wpm typing, minus recording and processing time.", Theme.Regular(8.5f), Theme.Muted)
        {
            AccessibleDescription = "Time saved is an estimate based on typing at 40 words per minute minus dictation time."
        };
        workspace.Controls.Add(footnote, 0, 6);

        _detailHeader = new FlushLabel("Transcript", Theme.Semibold(11), Theme.Ink);
        workspace.Controls.Add(_detailHeader, 2, 0);
        _detailMetadata = new FlushLabel("Select a dictation to read the full transcript.", Theme.Regular(9), Theme.Muted)
        {
            AccessibleName = "Transcript metadata"
        };
        workspace.Controls.Add(_detailMetadata, 2, 2);

        _detail = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            BackColor = Theme.Surface,
            ForeColor = Theme.Ink,
            Font = Theme.Regular(10.5f),
            BorderStyle = BorderStyle.None,
            AccessibleName = "Full transcript",
            AccessibleDescription = "The complete text of the selected dictation. You can use Ctrl+C to copy selected text.",
            TabIndex = 2,
            Margin = Padding.Empty
        };
        Theme.ScrollBarsWhenNeeded(_detail);
        var detailSurface = new BorderPanel { Padding = new Padding(14, 12, 4, 12) };
        detailSurface.Controls.Add(_detail);
        workspace.Controls.Add(detailSurface, 2, 4);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty, TabIndex = 3 };
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddColumn(actions, 12);
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _copy = Theme.Button("&Copy transcript", primary: true);
        _copy.Enabled = false;
        _copy.Dock = DockStyle.Fill;
        _copy.Click += (_, _) => CopySelection();
        actions.Controls.Add(_copy, 0, 0);
        _feedback = new FlushLabel("", Theme.Regular(9), Theme.Accent) { AccessibleName = "Action feedback" };
        actions.Controls.Add(_feedback, 2, 0);
        _clearHistory = Theme.Button("C&lear history");
        _clearHistory.Dock = DockStyle.Fill;
        _clearHistory.Click += (_, _) => ClearHistory();
        actions.Controls.Add(_clearHistory, 3, 0);
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            _feedback.Text = "";
        };
        workspace.Controls.Add(actions, 2, 6);

        ApplyScale();
        SetStatus("Ready", AppActivity.Ready);
        RefreshResults();
        Shown += (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            Location = new Point(Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            ApplyScale();
        };
        DpiChanged += (_, _) => ApplyScale();
    }

    /// <summary>Adds rows of fixed 96-DPI heights; -1 adds a row that takes the remaining space.</summary>
    private void AddRows(TableLayoutPanel table, params int[] heights)
    {
        table.RowCount = heights.Length;
        foreach (var height in heights)
        {
            var style = height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height);
            table.RowStyles.Add(style);
            if (height >= 0) _fixedSizes.Add((style, height));
        }
    }

    private void AddColumn(TableLayoutPanel table, int width)
    {
        var style = new ColumnStyle(SizeType.Absolute, width);
        table.ColumnStyles.Add(style);
        _fixedSizes.Add((style, width));
    }

    private void ApplyScale()
    {
        var scale = DeviceDpi / 96f;
        foreach (var (style, size) in _fixedSizes)
        {
            if (style is RowStyle row) row.Height = size * scale;
            else if (style is ColumnStyle column) column.Width = size * scale;
        }

        _results.ItemHeight = (int)Math.Round(64 * scale);
        PerformLayout();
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
        // The dot sits 16 px in from the band's edge, matching the card and pane text insets.
        var center = new PointF(16 * scale + diameter / 2, _statusIndicator.Height / 2f);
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
        _resultCount.Text = _search.TextLength > 0 ? $"{matches.Length:N0} of {items.Count:N0} match" : $"{items.Count:N0} saved on this device";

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
            _detailHeader.Text = "History unavailable";
            _detailMetadata.Text = "Repair history.json or clear history to start again.";
        }
        else if (items.Count == 0)
        {
            _historyEmpty.Text = $"No dictations yet.\r\nClick into any text field, hold {_hotkeyDisplay}, and speak.";
            _detailHeader.Text = "Ready for your first dictation";
            _detailMetadata.Text = "Your full transcript will appear here.";
        }
        else
        {
            _historyEmpty.Text = "No dictations match this search.\r\nTry a different phrase or clear the search.";
            _detailHeader.Text = "No transcript selected";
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
        using (var brush = new SolidBrush(isSelected ? Theme.AccentSoft : Theme.Surface))
            e.Graphics.FillRectangle(brush, e.Bounds);

        int Scale(int value) => (int)Math.Round(value * _results.DeviceDpi / 96d);
        if (isSelected)
        {
            using var bar = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top, Scale(3), e.Bounds.Height);
        }

        // 15 px plus the 1 px border puts row text on the same 16 px inset as the transcript.
        var inset = Scale(15);
        var width = e.Bounds.Width - inset * 2;
        var meta = new Rectangle(e.Bounds.Left + inset, e.Bounds.Top + Scale(11), width, Scale(18));
        var preview = new Rectangle(e.Bounds.Left + inset, e.Bounds.Top + Scale(33), width, Scale(20));
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, row.DateLabel, _rowMetaFont, meta, Theme.Muted, flags);
        TextRenderer.DrawText(e.Graphics, row.CountAndDelivery, _rowMetaFont, meta, row.Result.Pasted ? Theme.Muted : Theme.Warning, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(e.Graphics, row.Preview, _rowPreviewFont, preview, Theme.Ink, flags);

        if (isSelected && (e.State & DrawItemState.Focus) != 0 && _results.Focused)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -2, -2), Theme.Ink, Theme.AccentSoft);
        else
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }
    }

    private void ShowSelection()
    {
        if (_results.SelectedItem is not HistoryRow row)
            return;

        _detailHeader.Text = "Transcript";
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

    private (Panel Panel, Label Value) CreateStatCard(string title)
    {
        var panel = new BorderPanel
        {
            Padding = new Padding(16, 14, 16, 12),
            AccessibleRole = AccessibleRole.Grouping,
            AccessibleName = title
        };
        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty, BackColor = Theme.Surface };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRows(content, 18, -1);
        var value = new FlushLabel("0", Theme.Semibold(20), Theme.Ink) { AccessibleName = title, TextAlign = ContentAlignment.BottomLeft };
        panel.Controls.Add(content);
        content.Controls.Add(new FlushLabel(title, Theme.Semibold(8.5f), Theme.Muted) { TextAlign = ContentAlignment.TopLeft }, 0, 0);
        content.Controls.Add(value, 0, 1);
        return (panel, value);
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
                    0 => $"Today, {local:h:mm tt}",
                    1 => $"Yesterday, {local:h:mm tt}",
                    _ => local.ToString("MMM d, yyyy, h:mm tt")
                };
            }
        }
        public string CountAndDelivery => $"{Result.Words:N0} {(Result.Words == 1 ? "word" : "words")}  ·  {(Result.Pasted ? "Pasted" : "Not pasted")}";
        public string Preview => Result.Text.ReplaceLineEndings(" ").Trim();
        public string Caption => $"{DateLabel}; {CountAndDelivery}; {Preview}";
        public string DetailMetadata => $"{Result.CreatedAt.ToLocalTime():MMM d, yyyy, h:mm tt}  ·  {Result.Words:N0} words  ·  took {Result.ElapsedSeconds:N1} s  ·  {(Result.Pasted ? "Pasted" : "Not pasted")}";
    }
}
