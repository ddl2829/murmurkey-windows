using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Config;
using WindowsPtt.Interop;
using WindowsPtt.Services;

namespace WindowsPtt.UI;

/// <summary>
/// Settings on two tabs, General and Advanced, each in two columns. The window sizes itself to the
/// taller tab, so every field is visible without scrolling and switching tabs never resizes it.
/// </summary>
public sealed class SettingsForm : Form
{
    private const int ColumnWidth = 440;
    private const int ColumnGap = 40;
    private const int FieldHeight = 34;

    private readonly TextBox _whisperExeTextBox;
    private readonly ComboBox _modelComboBox;
    private readonly ComboBox _microphoneComboBox;
    private readonly TextBox _whisperModelTextBox;
    private readonly CheckBox _autoDownloadCheckbox;
    private readonly CheckBox _keepModelLoadedCheckbox;
    private readonly TextBox _argumentsTextBox;
    private readonly NumericUpDown _threadCountInput;
    private readonly NumericUpDown _sampleRateInput;
    private readonly NumericUpDown _channelsInput;
    private readonly Button _captureHotkeyButton;
    private readonly Label _hotkeyLabel;
    private readonly CheckBox _livePreviewCheckbox;
    private readonly DictionaryEditor _dictionaryEditor;
    private readonly CheckBox _spokenCommandsCheckbox;
    private readonly CheckBox _wakePhraseCheckbox;
    private readonly TextBox _wakeStartTextBox;
    private readonly TextBox _wakeStopTextBox;
    private readonly TextBox _vocabularyTextBox;
    private List<DictionaryEntry> _dictionary;
    private HotkeyGesture _hotkey;
    private bool _capturingHotkey;
    private Keys? _pendingModifierKey;
    private Action<bool> _showTab = _ => { };
    private bool _advancedShown;

    public SettingsForm(AppSettings settings)
    {
        Text = "MurmurKey Settings";
        Icon = AppIconLoader.LoadTrayIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        Font = Theme.Regular(10);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(0, 0, 28, 20);

        _hotkey = settings.ParsedHotkey;
        _dictionary = settings.Dictionary;

        _captureHotkeyButton = Theme.Button("Change shortcut", height: FieldHeight);
        _captureHotkeyButton.AccessibleName = "Change push-to-talk shortcut";
        _captureHotkeyButton.Click += (_, _) => BeginHotkeyCapture();
        _hotkeyLabel = new WrapLabel(_hotkey.ToDisplayString(), Theme.Semibold(10.5f), Theme.Accent, ColumnWidth - _captureHotkeyButton.Width - 14)
        {
            AccessibleName = "Current push-to-talk shortcut"
        };

        _microphoneComboBox = CreateComboBox("Microphone");
        LoadMicrophones(settings.MicrophoneName);
        _livePreviewCheckbox = CreateCheckBox("Show what you're saying in the overlay while recording", settings.LivePreview,
            "Show a live transcription preview while recording");
        _livePreviewCheckbox.AccessibleDescription = "Transcribes in the background while you speak. Uses extra CPU.";

        _modelComboBox = CreateComboBox("Recognition model");
        _modelComboBox.Width = 220;
        _modelComboBox.Items.AddRange(WhisperModelCatalog.All.Cast<object>().ToArray());
        _modelComboBox.SelectedItem = WhisperModelCatalog.Normalize(settings.SelectedModel);
        _autoDownloadCheckbox = CreateCheckBox("Download the model automatically if it's missing", settings.AutoDownloadModel,
            "Automatically download the selected model when missing");
        _keepModelLoadedCheckbox = CreateCheckBox("Keep the model loaded for faster results", settings.KeepModelLoaded,
            "Keep the speech model loaded for faster transcription");

        _dictionaryEditor = new DictionaryEditor(settings.Dictionary, ColumnWidth, listHeight: 150);
        _spokenCommandsCheckbox = CreateCheckBox("Act on \"new line\", \"new paragraph\", and \"scratch that\"", settings.SpokenCommands,
            "Act on the spoken commands new line, new paragraph, and scratch that");
        _wakePhraseCheckbox = CreateCheckBox("Start hands-free dictation when I say the start phrase", settings.WakePhrase,
            "Start hands-free dictation when I say the start phrase");
        _wakeStartTextBox = CreateTextBox(settings.WakeStartPhrase, "Start phrase");
        _wakeStartTextBox.PlaceholderText = WakePhrase.DefaultStart;
        _wakeStopTextBox = CreateTextBox(settings.WakeStopPhrase, "Stop phrase");
        _wakeStopTextBox.PlaceholderText = WakePhrase.DefaultStop;
        _vocabularyTextBox = CreateTextBox(string.Join(", ", settings.Vocabulary), "Names and terms for Whisper to expect, separated by commas");
        _vocabularyTextBox.PlaceholderText = "Kubernetes, Priya, PostgreSQL";

        _whisperExeTextBox = CreateTextBox(settings.WhisperExecutablePath, "Whisper CLI executable path");
        _whisperModelTextBox = CreateTextBox(settings.WhisperModelPath, "Recognition model file path");
        _argumentsTextBox = CreateTextBox(settings.WhisperArgumentsTemplate, "Whisper CLI argument template", multiline: true);
        _threadCountInput = CreateNumberInput(settings.ThreadCount, 1, 64, "CPU thread count");
        _sampleRateInput = CreateNumberInput(settings.SampleRate, 8000, 48000, "Audio sample rate in hertz", increment: 1000);
        _channelsInput = CreateNumberInput(settings.Channels, 1, 2, "Audio channel count");

        _modelComboBox.SelectedIndexChanged += (_, _) =>
        {
            if (_modelComboBox.SelectedItem is string modelName)
            {
                _whisperModelTextBox.Text = WhisperModelCatalog.GetDefaultPath(modelName);
            }
        };

        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Location = new Point(28, 22),
            Margin = Padding.Empty
        };
        for (var i = 0; i < 3; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var header = Column(ColumnWidth * 2 + ColumnGap);
        header.Controls.Add(new WrapLabel("Settings", Theme.Semibold(18), Theme.Ink, ColumnWidth));
        header.Controls.Add(new WrapLabel("Choose how you start dictating, what MurmurKey listens with, and how it fixes words.", Theme.Regular(10), Theme.Muted, ColumnWidth * 2 + ColumnGap) { Margin = new Padding(0, 4, 0, 16) });
        var generalTab = new TabButton("General");
        var advancedTab = new TabButton("Advanced") { Margin = new Padding(24, 0, 0, 0) };
        header.Controls.Add(Row(generalTab, advancedTab));
        header.Controls.Add(new Panel { Size = new Size(ColumnWidth * 2 + ColumnGap, 1), BackColor = Theme.Border, Margin = new Padding(0, 0, 0, 24) });
        root.Controls.Add(header, 0, 0);

        var left = Column(ColumnWidth);
        AddSection(left, "Push to talk", first: true);
        AddField(left, "Shortcut", Row(_captureHotkeyButton, Centered(_hotkeyLabel, 14)),
            "Hold the shortcut while you speak. Double-press it for hands-free mode, which listens until you press it again; there, Right Alt adds a screenshot of the focused window to the text. Press Esc to cancel changing it.");
        var refresh = Theme.Button("Refresh", height: FieldHeight);
        refresh.AccessibleName = "Refresh microphone list";
        refresh.Click += (_, _) => LoadMicrophones((_microphoneComboBox.SelectedItem as MicrophoneChoice)?.Name ?? string.Empty);
        _microphoneComboBox.Width = ColumnWidth - refresh.Width - 8;
        refresh.Margin = new Padding(8, 0, 0, 0);
        // The owner-drawn box settles its height once its window exists.
        _microphoneComboBox.SizeChanged += (_, _) => refresh.Height = _microphoneComboBox.Height;
        AddField(left, "Microphone", Row(_microphoneComboBox, refresh),
            "If this microphone is unplugged, MurmurKey records with the Windows default.");
        AddField(left, "Live preview", _livePreviewCheckbox);
        left.Controls.Add(WithMargin(Helper("Transcribes in the background while you speak, which keeps the CPU busy."), new Padding(0, 2, 0, 0)));
        AddField(left, "Wake phrase", _wakePhraseCheckbox);
        var phraseWidth = (ColumnWidth - 16) / 2;
        var phrases = Row(Column(phraseWidth), Column(phraseWidth));
        phrases.Controls[1].Margin = new Padding(16, 0, 0, 0);
        AddField((FlowLayoutPanel)phrases.Controls[0], "Start phrase", new InputShell(_wakeStartTextBox) { Dock = DockStyle.None, Size = new Size(phraseWidth, FieldHeight) });
        AddField((FlowLayoutPanel)phrases.Controls[1], "Stop phrase", new InputShell(_wakeStopTextBox) { Dock = DockStyle.None, Size = new Size(phraseWidth, FieldHeight) });
        left.Controls.Add(phrases);
        left.Controls.Add(WithMargin(Helper("Two or three distinct words that you would not say otherwise work best. Close mishearings still count. While idle, MurmurKey keeps the microphone open and transcribes speech nearby to listen for the phrase, which uses CPU whenever someone talks; nothing it hears is saved."), new Padding(0, 6, 0, 0)));

        var right = Column(ColumnWidth);
        right.Margin = new Padding(ColumnGap, 0, 0, 0);
        AddSection(right, "Recognition", first: true);
        AddField(right, "Speech model", _modelComboBox);
        right.Controls.Add(WithMargin(_autoDownloadCheckbox, new Padding(0, 12, 0, 0)));
        right.Controls.Add(WithMargin(_keepModelLoadedCheckbox, new Padding(0, 8, 0, 0)));
        right.Controls.Add(WithMargin(Helper("Keeping the model loaded uses memory for as long as MurmurKey runs."), new Padding(0, 6, 0, 0)));
        AddSection(right, "Dictionary");
        right.Controls.Add(WithMargin(Helper("Fix words Whisper keeps getting wrong. Corrections match whole words in any capitalization; leave \"Replace with\" empty to remove a word, such as \"um\"."), new Padding(0, 14, 0, 14)));
        right.Controls.Add(_dictionaryEditor);
        AddField(right, "Names and terms", Shell(_vocabularyTextBox),
            "Separate with commas. Whisper is told to expect these, so it spells them your way; every \"Replace with\" above is included too.");

        var engine = Column(ColumnWidth);
        AddSection(engine, "Whisper engine", first: true);
        AddField(engine, "whisper-cli executable", Shell(_whisperExeTextBox));
        AddField(engine, "Model file", Shell(_whisperModelTextBox));
        AddField(engine, "Command-line arguments", Boxed(_argumentsTextBox, 72),
            "Tokens: {model}, {input}, {output_base}, and {threads}. Used only when the model isn't kept loaded, or if the background server fails.");

        var audio = Column(ColumnWidth);
        audio.Margin = new Padding(ColumnGap, 0, 0, 0);
        AddSection(audio, "Audio", first: true);
        var numberWidth = (ColumnWidth - 2 * 16) / 3;
        var numbers = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        foreach (var (caption, input) in new[] { ("CPU threads", _threadCountInput), ("Sample rate (Hz)", _sampleRateInput), ("Channels", _channelsInput) })
        {
            var cell = Column(numberWidth);
            cell.Margin = new Padding(numbers.Controls.Count == 0 ? 0 : 16, 0, 0, 0);
            input.Width = numberWidth;
            AddField(cell, caption, input);
            numbers.Controls.Add(cell);
        }

        audio.Controls.Add(numbers);
        AddSection(audio, "Editing");
        AddField(audio, "Spoken commands", _spokenCommandsCheckbox);
        audio.Controls.Add(WithMargin(Helper("Say \"new line\" or \"new paragraph\" to break the text, or \"scratch that\" to delete the sentence you just said. Leave this off if you dictate these phrases literally."), new Padding(0, 2, 0, 0)));

        var general = Row(left, right);
        var advanced = Row(engine, audio);
        // Both tabs share one page area sized to the taller tab, so switching never resizes the window.
        var pages = new Panel { Margin = Padding.Empty };
        void FitPages()
        {
            var generalSize = general.GetPreferredSize(Size.Empty);
            var advancedSize = advanced.GetPreferredSize(Size.Empty);
            pages.Size = new Size(Math.Max(generalSize.Width, advancedSize.Width), Math.Max(generalSize.Height, advancedSize.Height));
        }

        FitPages();
        // Check boxes and owner-drawn lists settle their heights once their windows exist.
        Load += (_, _) => FitPages();
        pages.Controls.Add(general);
        pages.Controls.Add(advanced);
        root.Controls.Add(pages, 0, 1);

        void ShowTab(bool showAdvanced)
        {
            general.Visible = !showAdvanced;
            advanced.Visible = showAdvanced;
            generalTab.Selected = !showAdvanced;
            advancedTab.Selected = showAdvanced;
            _advancedShown = showAdvanced;
        }

        generalTab.Click += (_, _) => ShowTab(false);
        advancedTab.Click += (_, _) => ShowTab(true);
        _showTab = ShowTab;
        ShowTab(false);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 24, 0, 0)
        };
        var saveButton = Theme.Button("&Save", primary: true);
        saveButton.DialogResult = DialogResult.OK;
        var cancelButton = Theme.Button("&Cancel");
        cancelButton.DialogResult = DialogResult.Cancel;
        cancelButton.Margin = new Padding(0, 0, 8, 0);
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        root.Controls.Add(buttons, 0, 2);

        FormClosing += (_, _) =>
        {
            if (DialogResult == DialogResult.OK)
            {
                // Includes a rule typed into the fields but not yet added.
                _dictionary = _dictionaryEditor.GetEntries();
            }
        };
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public AppSettings UpdatedSettings => new()
    {
        WhisperExecutablePath = _whisperExeTextBox.Text.Trim(),
        SelectedModel = _modelComboBox.SelectedItem?.ToString() ?? WhisperModelCatalog.DefaultModel,
        WhisperModelPath = _whisperModelTextBox.Text.Trim(),
        AutoDownloadModel = _autoDownloadCheckbox.Checked,
        KeepModelLoaded = _keepModelLoadedCheckbox.Checked,
        WhisperArgumentsTemplate = _argumentsTextBox.Text.Trim(),
        ThreadCount = (int)_threadCountInput.Value,
        Hotkey = _hotkey.ToString(),
        MicrophoneName = (_microphoneComboBox.SelectedItem as MicrophoneChoice)?.Name ?? string.Empty,
        SampleRate = (int)_sampleRateInput.Value,
        Channels = (int)_channelsInput.Value,
        LivePreview = _livePreviewCheckbox.Checked,
        SpokenCommands = _spokenCommandsCheckbox.Checked,
        WakePhrase = _wakePhraseCheckbox.Checked,
        WakeStartPhrase = _wakeStartTextBox.Text.Trim(),
        WakeStopPhrase = _wakeStopTextBox.Text.Trim(),
        Vocabulary = VocabularyPrompt.ParseTerms(_vocabularyTextBox.Text),
        Dictionary = _dictionary
    };

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturingHotkey)
        {
            var keyCode = keyData & Keys.KeyCode;
            if (keyCode == Keys.Escape)
            {
                EndHotkeyCapture();
                return true;
            }

            if (keyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
            {
                // A bare modifier (such as the default Right Ctrl) is captured on release
                // if no other key is pressed first.
                _pendingModifierKey = GetSideSpecificModifier(keyCode);
                return true;
            }

            _pendingModifierKey = null;
            _hotkey = HotkeyGesture.FromKeyEvent(keyData);
            _hotkeyLabel.Text = _hotkey.ToDisplayString();
            EndHotkeyCapture();
            return true;
        }

        if (keyData is (Keys.Control | Keys.Tab) or (Keys.Control | Keys.Shift | Keys.Tab))
        {
            _showTab(!_advancedShown);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (_capturingHotkey && _pendingModifierKey is { } modifier
            && GetSideSpecificModifier(e.KeyCode) is null
            && IsSameModifier(e.KeyCode, modifier))
        {
            _hotkey = HotkeyGesture.Parse(modifier.ToString());
            EndHotkeyCapture();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        base.OnKeyUp(e);
    }

    private static Keys? GetSideSpecificModifier(Keys keyCode)
    {
        return keyCode switch
        {
            Keys.ControlKey when NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL) => Keys.RControlKey,
            Keys.ControlKey when NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL) => Keys.LControlKey,
            Keys.ShiftKey when NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT) => Keys.RShiftKey,
            Keys.ShiftKey when NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT) => Keys.LShiftKey,
            Keys.Menu when NativeMethods.IsKeyDown(NativeMethods.VK_RMENU) => Keys.RMenu,
            Keys.Menu when NativeMethods.IsKeyDown(NativeMethods.VK_LMENU) => Keys.LMenu,
            _ => null
        };
    }

    private static bool IsSameModifier(Keys released, Keys sideSpecific)
    {
        return released switch
        {
            Keys.ControlKey => sideSpecific is Keys.LControlKey or Keys.RControlKey,
            Keys.ShiftKey => sideSpecific is Keys.LShiftKey or Keys.RShiftKey,
            Keys.Menu => sideSpecific is Keys.LMenu or Keys.RMenu,
            _ => false
        };
    }

    private void BeginHotkeyCapture()
    {
        _pendingModifierKey = null;
        _capturingHotkey = true;
        _captureHotkeyButton.Text = "Listening…";
        _captureHotkeyButton.BackColor = Theme.AccentSoft;
        _captureHotkeyButton.FlatAppearance.BorderColor = Theme.Accent;
        _hotkeyLabel.ForeColor = Theme.Muted;
        _hotkeyLabel.Font = Theme.Regular(9.5f);
        _hotkeyLabel.Text = "Press a key or combination, such as Right Ctrl, F8, or Ctrl + Shift + D";
    }

    private void EndHotkeyCapture()
    {
        _pendingModifierKey = null;
        _capturingHotkey = false;
        _captureHotkeyButton.Text = "Change shortcut";
        Theme.ApplyButtonColors(_captureHotkeyButton, primary: false);
        _hotkeyLabel.ForeColor = Theme.Accent;
        _hotkeyLabel.Font = Theme.Semibold(10.5f);
        _hotkeyLabel.Text = _hotkey.ToDisplayString();
    }

    private void LoadMicrophones(string selectedName)
    {
        var selected = new MicrophoneChoice(string.Empty, "Windows default microphone");
        _microphoneComboBox.Items.Clear();
        _microphoneComboBox.Items.Add(selected);
        IReadOnlyList<string> names;
        try
        {
            names = MicrophoneCatalog.GetNames();
        }
        catch (Exception)
        {
            names = [];
        }

        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var choice = new MicrophoneChoice(name, name);
            _microphoneComboBox.Items.Add(choice);
            if (string.Equals(name, selectedName, StringComparison.OrdinalIgnoreCase))
            {
                selected = choice;
            }
        }

        if (selectedName.Length > 0 && selected.Name.Length == 0)
        {
            // Keep a saved microphone that is unplugged right now instead of silently dropping it.
            selected = new MicrophoneChoice(selectedName, $"{selectedName} (not connected)");
            _microphoneComboBox.Items.Add(selected);
        }

        _microphoneComboBox.SelectedItem = selected;
    }

    private sealed record MicrophoneChoice(string Name, string Label)
    {
        public override string ToString() => Label;
    }

    /// <summary>A top-down stack of fixed width; every field in it shares the same left edge.</summary>
    private static FlowLayoutPanel Column(int width) => new()
    {
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        MinimumSize = new Size(width, 0),
        MaximumSize = new Size(width, 0),
        Margin = Padding.Empty,
        Padding = Padding.Empty
    };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Padding = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }

    /// <summary>Gives a label beside a field-height control a top margin that centers its first line.</summary>
    private static Control Centered(Label label, int left)
    {
        var lineHeight = TextRenderer.MeasureText("Ag", label.Font, Size.Empty, TextFormatFlags.NoPadding).Height;
        label.Margin = new Padding(left, Math.Max(0, (FieldHeight - lineHeight) / 2), 0, 0);
        return label;
    }

    private static Control WithMargin(Control control, Padding margin)
    {
        control.Margin = margin;
        return control;
    }

    private static void AddSection(FlowLayoutPanel column, string text, bool first = false)
    {
        column.Controls.Add(new SectionHeading(text, column.MaximumSize.Width) { Margin = new Padding(0, first ? 0 : 28, 0, 0) });
    }

    private static void AddField(FlowLayoutPanel column, string label, Control control, string? helper = null)
    {
        column.Controls.Add(new WrapLabel(label, Theme.Semibold(9.5f), Theme.Ink, column.MaximumSize.Width) { Margin = new Padding(0, 14, 0, 6) });
        control.Margin = Padding.Empty;
        column.Controls.Add(control);
        if (helper is not null)
        {
            column.Controls.Add(WithMargin(Helper(helper), new Padding(0, 6, 0, 0)));
        }
    }

    private static WrapLabel Helper(string text) => new(text, Theme.Regular(9), Theme.Muted, ColumnWidth);

    private static Control Shell(TextBox textBox) => new InputShell(textBox) { Dock = DockStyle.None, Size = new Size(ColumnWidth, FieldHeight) };

    private static Control Boxed(TextBox textBox, int height)
    {
        var box = new BorderPanel { Dock = DockStyle.None, Size = new Size(ColumnWidth, height), Padding = new Padding(10, 8, 2, 8) };
        textBox.BorderStyle = BorderStyle.None;
        textBox.Dock = DockStyle.Fill;
        box.Controls.Add(textBox);
        return box;
    }

    private static CheckBox CreateCheckBox(string text, bool isChecked, string accessibleName) => new()
    {
        Text = text,
        AutoSize = true,
        Checked = isChecked,
        ForeColor = Theme.Ink,
        AccessibleName = accessibleName,
        Margin = Padding.Empty
    };

    private ComboBox CreateComboBox(string accessibleName)
    {
        // Owner-drawn so the box matches the height of the buttons and text fields beside it.
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = (int)Math.Round((FieldHeight - 6) * DeviceDpi / 96d),
            Width = ColumnWidth,
            BackColor = Theme.Surface,
            ForeColor = Theme.Ink,
            AccessibleName = accessibleName,
            Margin = Padding.Empty
        };
        combo.DrawItem += (_, e) =>
        {
            e.DrawBackground();
            if (e.Index >= 0)
            {
                var selected = (e.State & DrawItemState.Selected) != 0;
                var bounds = Rectangle.FromLTRB(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Right - 4, e.Bounds.Bottom);
                TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), combo.Font, bounds,
                    selected ? SystemColors.HighlightText : Theme.Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        };
        return combo;
    }

    private static TextBox CreateTextBox(string value, string accessibleName, bool multiline = false)
    {
        var textBox = new TextBox { Text = value, Multiline = multiline, AccessibleName = accessibleName, Margin = Padding.Empty };
        if (multiline) Theme.ScrollBarsWhenNeeded(textBox);
        return textBox;
    }

    private static NumericUpDown CreateNumberInput(int value, int minimum, int maximum, string accessibleName, int increment = 1) => new()
    {
        Minimum = minimum,
        Maximum = maximum,
        Increment = increment,
        Value = value,
        BackColor = Theme.Surface,
        ForeColor = Theme.Ink,
        AccessibleName = accessibleName,
        Margin = Padding.Empty
    };
}
