using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Config;
using WindowsPtt.Interop;
using WindowsPtt.Services;

namespace WindowsPtt.UI;

public sealed class SettingsForm : Form
{
    private static readonly Color Paper = Color.FromArgb(247, 246, 240);
    private static readonly Color Ink = Color.FromArgb(40, 46, 43);
    private static readonly Color Forest = Color.FromArgb(36, 91, 70);
    private static readonly Color Sage = Color.FromArgb(226, 237, 226);
    private static readonly Color Muted = Color.FromArgb(93, 104, 97);
    private static readonly Color Border = Color.FromArgb(188, 202, 190);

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
    private readonly TextBox _dictionaryTextBox;
    private List<DictionaryEntry> _dictionary;
    private HotkeyGesture _hotkey;
    private bool _capturingHotkey;
    private Keys? _pendingModifierKey;

    public SettingsForm(AppSettings settings)
    {
        Text = "MurmurKey Settings";
        Icon = AppIconLoader.LoadTrayIcon();
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        MinimumSize = new Size(700, 500);
        ClientSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Paper;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 10);

        _hotkey = settings.ParsedHotkey;
        _dictionary = settings.Dictionary;
        _livePreviewCheckbox = new CheckBox
        {
            Text = "Show what you are saying in the on-screen overlay while recording",
            AutoSize = true,
            Checked = settings.LivePreview,
            ForeColor = Ink,
            AccessibleName = "Show a live transcription preview while recording",
            AccessibleDescription = "Transcribes in the background while you speak. Uses extra CPU.",
            Margin = Padding.Empty
        };
        _dictionaryTextBox = CreateTextBox(TranscriptDictionary.Format(settings.Dictionary), "Dictionary rules, one per line", multiline: true, height: 120);
        _dictionaryTextBox.AcceptsReturn = true;

        _whisperExeTextBox = CreateTextBox(settings.WhisperExecutablePath, "Whisper CLI executable path");
        _modelComboBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 240,
            BackColor = Color.White,
            ForeColor = Ink,
            AccessibleName = "Recognition model",
            Margin = new Padding(0, 0, 0, 6)
        };
        _modelComboBox.Items.AddRange(WhisperModelCatalog.All.Cast<object>().ToArray());
        _modelComboBox.SelectedItem = WhisperModelCatalog.Normalize(settings.SelectedModel);
        _microphoneComboBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 360,
            BackColor = Color.White,
            ForeColor = Ink,
            AccessibleName = "Microphone",
            Margin = Padding.Empty
        };
        LoadMicrophones(settings.MicrophoneName);
        _whisperModelTextBox = CreateTextBox(settings.WhisperModelPath, "Recognition model file path");
        _autoDownloadCheckbox = new CheckBox
        {
            Text = "Download the selected model automatically when it is missing",
            AutoSize = true,
            Checked = settings.AutoDownloadModel,
            ForeColor = Ink,
            AccessibleName = "Automatically download the selected model when missing",
            Margin = Padding.Empty
        };
        _keepModelLoadedCheckbox = new CheckBox
        {
            Text = "Keep the model loaded for faster results (uses memory while MurmurKey runs)",
            AutoSize = true,
            Checked = settings.KeepModelLoaded,
            ForeColor = Ink,
            AccessibleName = "Keep the speech model loaded for faster transcription",
            Margin = Padding.Empty
        };
        _argumentsTextBox = CreateTextBox(settings.WhisperArgumentsTemplate, "Whisper CLI argument template", multiline: true, height: 82);
        _threadCountInput = CreateNumberInput(settings.ThreadCount, 1, 64, "CPU thread count");
        _sampleRateInput = CreateNumberInput(settings.SampleRate, 8000, 48000, "Audio sample rate in hertz", increment: 1000);
        _channelsInput = CreateNumberInput(settings.Channels, 1, 2, "Audio channel count");
        _captureHotkeyButton = CreateButton("Change shortcut");
        _captureHotkeyButton.AccessibleName = "Change push-to-talk shortcut";
        _hotkeyLabel = new Label
        {
            Text = _hotkey.ToDisplayString(),
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = Forest,
            Padding = new Padding(4, 8, 8, 0),
            AccessibleName = "Current push-to-talk shortcut",
            Margin = new Padding(8, 0, 0, 0)
        };

        _captureHotkeyButton.Click += (_, _) => BeginHotkeyCapture();
        _modelComboBox.SelectedIndexChanged += (_, _) =>
        {
            if (_modelComboBox.SelectedItem is string modelName)
            {
                _whisperModelTextBox.Text = WhisperModelCatalog.GetDefaultPath(modelName);
            }
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(24, 20, 24, 18),
            BackColor = Paper
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(layout);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Paper,
            Margin = Padding.Empty
        };
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Controls.Add(CreateHeaderLabel("MurmurKey settings", 22, FontStyle.Bold, Forest), 0, 0);
        header.Controls.Add(CreateHeaderLabel("Set your shortcut and choose a speech model.", 10, FontStyle.Regular, Muted), 0, 1);
        layout.Controls.Add(header, 0, 0);

        var scrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Paper,
            Padding = new Padding(0, 4, 0, 8)
        };
        layout.Controls.Add(scrollPanel, 0, 1);

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 10,
            BackColor = Paper,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < fields.RowCount; row++)
        {
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        scrollPanel.Controls.Add(fields);

        AddSection(fields, 0, "PUSH TO TALK");
        AddField(fields, 1, "Shortcut", CreateHotkeyPanel());
        AddField(fields, 2, "Microphone", CreateMicrophonePanel());
        AddField(fields, 3, "Live preview", CreateLivePreviewPanel());
        AddSection(fields, 4, "RECOGNITION");
        AddField(fields, 5, "Speech model", CreateModelPanel());
        AddSection(fields, 6, "DICTIONARY");
        AddField(fields, 7, "Corrections", CreateDictionaryPanel());

        var advancedToggle = new CheckBox
        {
            Text = "Show advanced settings",
            AutoSize = true,
            ForeColor = Forest,
            Font = new Font(Font, FontStyle.Bold),
            AccessibleName = "Show advanced settings",
            AccessibleDescription = "Show or hide engine paths, command arguments, and audio settings.",
            Margin = new Padding(0, 14, 0, 8)
        };
        fields.Controls.Add(advancedToggle, 0, 8);
        fields.SetColumnSpan(advancedToggle, 2);

        var advancedFields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 8,
            BackColor = Paper,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        advancedFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        advancedFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < advancedFields.RowCount; row++)
        {
            advancedFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        AddSection(advancedFields, 0, "WHISPER ENGINE");
        AddField(advancedFields, 1, "CLI executable", _whisperExeTextBox);
        AddField(advancedFields, 2, "Model file path", _whisperModelTextBox);
        AddField(advancedFields, 3, "CLI argument template", CreateArgumentsPanel());
        AddSection(advancedFields, 4, "AUDIO");
        AddField(advancedFields, 5, "CPU threads", _threadCountInput);
        AddField(advancedFields, 6, "Sample rate (Hz)", _sampleRateInput);
        AddField(advancedFields, 7, "Audio channels", _channelsInput);
        advancedFields.Visible = false;
        fields.Controls.Add(advancedFields, 0, 9);
        fields.SetColumnSpan(advancedFields, 2);
        advancedToggle.CheckedChanged += (_, _) => advancedFields.Visible = advancedToggle.Checked;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = Paper,
            Margin = Padding.Empty
        };
        var saveButton = CreateButton("&Save", primary: true);
        saveButton.DialogResult = DialogResult.OK;
        var cancelButton = CreateButton("&Cancel");
        cancelButton.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 2);
        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK)
            {
                return;
            }

            var entries = TranscriptDictionary.Parse(_dictionaryTextBox.Text, out var errors);
            if (errors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, errors), "Check your dictionary", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dictionaryTextBox.Focus();
                e.Cancel = true;
                return;
            }

            _dictionary = entries;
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
        _captureHotkeyButton.Text = "Listening for keys…";
        _captureHotkeyButton.BackColor = Sage;
        _captureHotkeyButton.FlatAppearance.BorderColor = Forest;
        _hotkeyLabel.ForeColor = Muted;
        _hotkeyLabel.Text = "Press a key or combination (e.g. Right Ctrl, F8, Ctrl + Shift + D)";
    }

    private void EndHotkeyCapture()
    {
        _pendingModifierKey = null;
        _capturingHotkey = false;
        _captureHotkeyButton.Text = "Change shortcut";
        _captureHotkeyButton.BackColor = Color.White;
        _captureHotkeyButton.FlatAppearance.BorderColor = Border;
        _hotkeyLabel.ForeColor = Forest;
        _hotkeyLabel.Text = _hotkey.ToDisplayString();
    }

    private Control CreateHotkeyPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var shortcutRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Paper,
            Margin = Padding.Empty
        };
        shortcutRow.Controls.Add(_captureHotkeyButton);
        shortcutRow.Controls.Add(_hotkeyLabel);
        panel.Controls.Add(shortcutRow, 0, 0);
        panel.Controls.Add(CreateHelperLabel("Hold this shortcut while speaking. Press Esc to cancel capture.\nDouble-press it for hands-free: MurmurKey keeps listening until you press it again,\nand Right Alt adds a screenshot of the focused window at that point in the text."), 0, 1);
        return panel;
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

    private Control CreateMicrophonePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = Paper,
            Margin = Padding.Empty
        };
        var refresh = CreateButton("Refresh");
        refresh.AccessibleName = "Refresh microphone list";
        refresh.Click += (_, _) => LoadMicrophones((_microphoneComboBox.SelectedItem as MicrophoneChoice)?.Name ?? string.Empty);
        row.Controls.Add(_microphoneComboBox);
        row.Controls.Add(refresh);
        panel.Controls.Add(row, 0, 0);
        panel.Controls.Add(CreateHelperLabel("If the chosen microphone is unplugged, MurmurKey records with the Windows default."), 0, 1);
        return panel;
    }

    private sealed record MicrophoneChoice(string Name, string Label)
    {
        public override string ToString() => Label;
    }

    private Control CreateLivePreviewPanel()
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.Controls.Add(_livePreviewCheckbox);
        panel.Controls.Add(CreateHelperLabel("Transcribes in the background while you speak, which uses extra CPU."));
        return panel;
    }

    private Control CreateDictionaryPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 124));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _dictionaryTextBox.Dock = DockStyle.Fill;
        panel.Controls.Add(_dictionaryTextBox, 0, 0);
        panel.Controls.Add(CreateHelperLabel($"One per line: heard {TranscriptDictionary.Separator} replacement, e.g. \"cloud code {TranscriptDictionary.Separator} Claude Code\".\nWhole words, any capitalization. Leave the replacement empty to remove a word."), 0, 1);
        return panel;
    }

    private Control CreateModelPanel()
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.Controls.Add(_modelComboBox);
        panel.Controls.Add(_autoDownloadCheckbox);
        panel.Controls.Add(_keepModelLoadedCheckbox);
        return panel;
    }

    private Control CreateArgumentsPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Paper,
            Margin = new Padding(0, 2, 0, 2)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _argumentsTextBox.Dock = DockStyle.Fill;
        panel.Controls.Add(_argumentsTextBox, 0, 0);
        panel.Controls.Add(CreateHelperLabel("Tokens: {model}, {input}, {output_base}, and {threads}.\nUsed only when the model is not kept loaded, or if the background server fails."), 0, 1);
        return panel;
    }

    private static void AddSection(TableLayoutPanel layout, int row, string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = Forest,
            BackColor = Sage,
            Padding = new Padding(10, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 12, 0, 5)
        };
        layout.Controls.Add(label, 0, row);
        layout.SetColumnSpan(label, 2);
    }

    private static void AddField(TableLayoutPanel layout, int row, string labelText, Control control)
    {
        var label = new Label
        {
            Text = labelText,
            AutoSize = true,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 7, 8, 0),
            Margin = new Padding(0, 4, 0, 4)
        };
        control.Margin = new Padding(0, 4, 0, 6);
        layout.Controls.Add(label, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private static TextBox CreateTextBox(string value, string accessibleName, bool multiline = false, int height = 0)
    {
        return new TextBox
        {
            Text = value,
            Dock = DockStyle.Fill,
            Multiline = multiline,
            Height = height > 0 ? height : 26,
            ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
            BackColor = Color.White,
            ForeColor = Ink,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = accessibleName,
            Margin = Padding.Empty
        };
    }

    private static NumericUpDown CreateNumberInput(int value, int minimum, int maximum, string accessibleName, int increment = 1)
    {
        return new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Increment = increment,
            Value = value,
            Width = 140,
            BackColor = Color.White,
            ForeColor = Ink,
            AccessibleName = accessibleName,
            Margin = Padding.Empty
        };
    }

    private static Button CreateButton(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 36,
            MinimumSize = new Size(112, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Forest : Color.White,
            ForeColor = primary ? Color.White : Forest,
            Padding = new Padding(10, 2, 10, 2),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 0, 0)
        };
        button.FlatAppearance.BorderColor = Border;
        if (primary)
        {
            button.FlatAppearance.BorderColor = Forest;
        }
        return button;
    }

    private static Label CreateHeaderLabel(string text, float size, FontStyle style, Color color)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            AutoSize = false,
            Font = new Font("Segoe UI", size, style),
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
    }

    private static Label CreateHelperLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = Muted,
            Padding = new Padding(0, 3, 0, 1),
            Margin = Padding.Empty
        };
    }

}
