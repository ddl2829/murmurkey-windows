using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Config;
using WindowsPtt.Interop;

namespace WindowsPtt.UI;

public sealed class SettingsForm : Form
{
    private readonly TextBox _whisperExeTextBox;
    private readonly ComboBox _modelComboBox;
    private readonly TextBox _whisperModelTextBox;
    private readonly CheckBox _autoDownloadCheckbox;
    private readonly TextBox _argumentsTextBox;
    private readonly NumericUpDown _threadCountInput;
    private readonly NumericUpDown _sampleRateInput;
    private readonly NumericUpDown _channelsInput;
    private readonly Button _captureHotkeyButton;
    private readonly Label _hotkeyLabel;
    private HotkeyGesture _hotkey;
    private bool _capturingHotkey;

    public SettingsForm(AppSettings settings)
    {
        Text = "Windows PTT Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 420);
        KeyPreview = true;

        _hotkey = settings.ParsedHotkey;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            Padding = new Padding(12)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _whisperExeTextBox = CreateTextBox(settings.WhisperExecutablePath);
        _modelComboBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Left,
            Width = 180
        };
        _modelComboBox.Items.AddRange(WhisperModelCatalog.All.Cast<object>().ToArray());
        _modelComboBox.SelectedItem = WhisperModelCatalog.Normalize(settings.SelectedModel);
        _whisperModelTextBox = CreateTextBox(settings.WhisperModelPath);
        _autoDownloadCheckbox = new CheckBox
        {
            Text = "Automatically download selected model when missing",
            AutoSize = true,
            Checked = settings.AutoDownloadModel
        };
        _argumentsTextBox = CreateTextBox(settings.WhisperArgumentsTemplate, multiline: true, height: 72);
        _threadCountInput = new NumericUpDown { Minimum = 1, Maximum = 64, Value = settings.ThreadCount, Dock = DockStyle.Left, Width = 120 };
        _sampleRateInput = new NumericUpDown { Minimum = 8000, Maximum = 48000, Increment = 1000, Value = settings.SampleRate, Dock = DockStyle.Left, Width = 120 };
        _channelsInput = new NumericUpDown { Minimum = 1, Maximum = 2, Value = settings.Channels, Dock = DockStyle.Left, Width = 120 };
        _captureHotkeyButton = new Button { Text = "Capture Hotkey", AutoSize = true };
        _hotkeyLabel = new Label { Text = _hotkey.ToString(), AutoSize = true, Padding = new Padding(8, 8, 0, 0) };

        _captureHotkeyButton.Click += (_, _) =>
        {
            _capturingHotkey = true;
            _hotkeyLabel.Text = "Press the desired shortcut...";
        };

        _modelComboBox.SelectedIndexChanged += (_, _) =>
        {
            if (_modelComboBox.SelectedItem is string modelName)
            {
                _whisperModelTextBox.Text = WhisperModelCatalog.GetDefaultPath(modelName);
            }
        };

        Controls.Add(table);
        table.Controls.Add(CreateLabel("Whisper EXE"), 0, 0);
        table.Controls.Add(_whisperExeTextBox, 1, 0);
        table.Controls.Add(CreateLabel("Model"), 0, 1);
        table.Controls.Add(CreateModelPanel(), 1, 1);
        table.Controls.Add(CreateLabel("Model Path"), 0, 2);
        table.Controls.Add(_whisperModelTextBox, 1, 2);
        table.Controls.Add(CreateLabel("CLI Arguments"), 0, 3);
        table.Controls.Add(_argumentsTextBox, 1, 3);
        table.Controls.Add(CreateLabel("Threads"), 0, 4);
        table.Controls.Add(_threadCountInput, 1, 4);
        table.Controls.Add(CreateLabel("Push-To-Talk"), 0, 5);
        table.Controls.Add(CreateHotkeyPanel(), 1, 5);
        table.Controls.Add(CreateLabel("Sample Rate"), 0, 6);
        table.Controls.Add(_sampleRateInput, 1, 6);
        table.Controls.Add(CreateLabel("Channels"), 0, 7);
        table.Controls.Add(_channelsInput, 1, 7);
        table.Controls.Add(CreateButtonsPanel(), 1, 8);
    }

    public AppSettings UpdatedSettings => new()
    {
        WhisperExecutablePath = _whisperExeTextBox.Text.Trim(),
        SelectedModel = _modelComboBox.SelectedItem?.ToString() ?? WhisperModelCatalog.DefaultModel,
        WhisperModelPath = _whisperModelTextBox.Text.Trim(),
        AutoDownloadModel = _autoDownloadCheckbox.Checked,
        WhisperArgumentsTemplate = _argumentsTextBox.Text.Trim(),
        ThreadCount = (int)_threadCountInput.Value,
        Hotkey = _hotkey.ToString(),
        SampleRate = (int)_sampleRateInput.Value,
        Channels = (int)_channelsInput.Value
    };

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturingHotkey)
        {
            var keyCode = keyData & Keys.KeyCode;
            if (keyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
            {
                return true;
            }

            _hotkey = HotkeyGesture.FromKeyEvent(keyData);
            _hotkeyLabel.Text = _hotkey.ToString();
            _capturingHotkey = false;
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private FlowLayoutPanel CreateHotkeyPanel()
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false
        };
        panel.Controls.Add(_captureHotkeyButton);
        panel.Controls.Add(_hotkeyLabel);
        return panel;
    }

    private Control CreateModelPanel()
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false
        };
        panel.Controls.Add(_modelComboBox);
        panel.Controls.Add(_autoDownloadCheckbox);
        return panel;
    }

    private FlowLayoutPanel CreateButtonsPanel()
    {
        var okButton = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = okButton;
        CancelButton = cancelButton;

        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill
        };
        panel.Controls.Add(cancelButton);
        panel.Controls.Add(okButton);
        return panel;
    }

    private static TextBox CreateTextBox(string value, bool multiline = false, int height = 0)
    {
        return new TextBox
        {
            Text = value,
            Dock = DockStyle.Fill,
            Multiline = multiline,
            Height = height > 0 ? height : 24,
            ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None
        };
    }

    private static Label CreateLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };
    }
}
