using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using WindowsPtt.Config;
using WindowsPtt.Interop;
using WindowsPtt.Services;

namespace WindowsPtt.UI;

public sealed class TrayAppContext : ApplicationContext
{
    private const int RecordingStartDelayMs = 100;

    private readonly SettingsStore _settingsStore = new();
    private readonly AppLogger _logger = new();
    private readonly NotifyIcon _notifyIcon;
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly WhisperTranscriber _transcriber;
    private readonly WhisperRuntimeDownloader _runtimeDownloader;
    private readonly WhisperModelDownloader _modelDownloader;
    private readonly NotificationSoundPlayer _soundPlayer = new();
    private readonly ClipboardPasteService _pasteService;
    private readonly SemaphoreSlim _transcriptionGate = new(1, 1);
    private readonly SynchronizationContext _uiContext;
    private readonly object _runtimePreparationSync = new();
    private readonly object _modelPreparationSync = new();
    private AppSettings _settings;
    private RecordingSession? _recording;
    private bool _hotkeyActive;
    private CancellationTokenSource? _pendingRecordingStart;
    private Task<WhisperRuntimeResult>? _runtimePreparationTask;
    private Task<ModelAvailabilityResult>? _modelPreparationTask;

    public TrayAppContext()
    {
        _transcriber = new WhisperTranscriber(_logger);
        _runtimeDownloader = new WhisperRuntimeDownloader(_logger);
        _modelDownloader = new WhisperModelDownloader(_logger);
        _pasteService = new ClipboardPasteService(_logger);
        _settings = _settingsStore.Load();
        _settings = ValidateSettings(_settings);
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _notifyIcon = new NotifyIcon
        {
            Icon = AppIconLoader.LoadTrayIcon(),
            Text = "MurmurKey",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };
        _keyboardHook = new GlobalKeyboardHook();
        _keyboardHook.KeyDown += OnGlobalKeyDown;
        _keyboardHook.KeyUp += OnGlobalKeyUp;

        _logger.Info($"Application started. settings='{_settingsStore.FilePath}', logs='{_logger.DirectoryPath}', hotkey='{GetCurrentHotkey()}', model='{_settings.SelectedModel}'");
        ShowStatus($"Ready. Hold {GetCurrentHotkey()} to dictate.", balloon: true);
        _ = EnsureModelReadyAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _keyboardHook.Dispose();
            CancelPendingRecordingStart();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _recording?.Dispose();
            _transcriptionGate.Dispose();
            _logger.Info("Application shutting down.");
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings...", null, (_, _) => OpenSettings());
        menu.Items.Add("Open Config File", null, (_, _) => OpenConfigFile());
        menu.Items.Add("Open Logs Folder", null, (_, _) => OpenLogsFolder());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        return menu;
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_settings.Clone());
        if (form.ShowDialog() == DialogResult.OK)
        {
            _settings = ValidateSettings(form.UpdatedSettings);
            _settingsStore.Save(_settings);
            _logger.Info($"Settings saved. hotkey='{_settings.Hotkey}', selected_model='{_settings.SelectedModel}', model_path='{_settings.WhisperModelPath}', auto_download={_settings.AutoDownloadModel}");
            ShowStatus($"Settings saved. Hold {GetCurrentHotkey()} to dictate.", balloon: true);
            _ = EnsureModelReadyAsync();
        }
    }

    private void OpenConfigFile()
    {
        var path = _settingsStore.FilePath;
        if (!File.Exists(path))
        {
            _settingsStore.Save(_settings);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "notepad.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }

    private void OpenLogsFolder()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{_logger.DirectoryPath}\"",
            UseShellExecute = true
        });
    }

    private void OnGlobalKeyDown(object? sender, GlobalKeyEventArgs e)
    {
        if (_recording is not null || _hotkeyActive || _pendingRecordingStart is not null)
        {
            return;
        }

        var hotkey = GetCurrentHotkey();
        if ((Keys)e.VirtualKeyCode == hotkey.Key && hotkey.MatchesCurrentState())
        {
            if (IsAssetPreparationInProgress())
            {
                _logger.Info("Hotkey ignored because application assets are still downloading.");
                ShowStatus("Speech engine is still downloading. Please wait.", balloon: true);
                return;
            }

            _logger.Info($"Hotkey pressed. Waiting {RecordingStartDelayMs}ms before recording.");
            _pendingRecordingStart = new CancellationTokenSource();
            _ = StartRecordingAfterDelayAsync(_pendingRecordingStart.Token);
        }
    }

    private void OnGlobalKeyUp(object? sender, GlobalKeyEventArgs e)
    {
        if (_pendingRecordingStart is not null && GetCurrentHotkey().ContainsVirtualKey(e.VirtualKeyCode))
        {
            _logger.Info("Hotkey released before recording delay elapsed. Ignoring accidental keypress.");
            CancelPendingRecordingStart();
            return;
        }

        if (!_hotkeyActive || _recording is null)
        {
            return;
        }

        if (GetCurrentHotkey().ContainsVirtualKey(e.VirtualKeyCode))
        {
            _logger.Info("Hotkey released. Stopping recording.");
            StopRecording();
        }
    }

    private void StartRecording()
    {
        DisposePendingRecordingStart();

        if (_transcriptionGate.CurrentCount == 0)
        {
            ShowStatus("Still transcribing the previous clip.", balloon: true);
            return;
        }

        var filePath = Path.Combine(Path.GetTempPath(), $"windows-ptt-{DateTime.Now:yyyyMMdd-HHmmssfff}.wav");
        var session = new RecordingSession(filePath, _settings.SampleRate, _settings.Channels);
        session.Stopped += OnRecordingStopped;
        session.Start();

        _recording = session;
        _hotkeyActive = true;
        _logger.Info($"Recording started. path='{filePath}', sample_rate={_settings.SampleRate}, channels={_settings.Channels}");
        UpdateTray(() => _notifyIcon.Text = "MurmurKey - Recording");
        _soundPlayer.PlayListeningCue();
    }

    private void StopRecording()
    {
        _hotkeyActive = false;
        _logger.Info("Recording stop requested.");
        _recording?.Stop();
        UpdateTray(() => _notifyIcon.Text = "MurmurKey - Processing");
    }

    private async void OnRecordingStopped(object? sender, NAudio.Wave.StoppedEventArgs e)
    {
        if (sender is not RecordingSession session)
        {
            return;
        }

        session.Stopped -= OnRecordingStopped;
        _recording = null;
        _logger.Info($"Recording stopped. path='{session.OutputPath}', exception_present={e.Exception is not null}");

        if (e.Exception is not null)
        {
            _logger.Error("Recording stopped with an error.", e.Exception);
            ShowError(e.Exception.Message);
            return;
        }

        await ProcessRecordingAsync(session.OutputPath);
    }

    private async Task ProcessRecordingAsync(string audioPath)
    {
        await _transcriptionGate.WaitAsync();
        try
        {
            if (IsAssetPreparationInProgress())
            {
                _logger.Info("Recording rejected because application assets are still downloading.");
                ShowStatus("Speech engine is still downloading. Please wait.", balloon: true);
                return;
            }

            var runtimeAvailability = await EnsureRuntimeReadyForUseAsync();
            _settings.WhisperExecutablePath = runtimeAvailability.ExecutablePath;
            var modelAvailability = await EnsureModelReadyForUseAsync();
            _settings.WhisperModelPath = modelAvailability.ModelPath;
            _settingsStore.Save(_settings);
            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Transcribing");
            var transcript = await _transcriber.TranscribeAsync(_settings, audioPath, CancellationToken.None);
            if (!TranscriptFilter.TryGetPasteableText(transcript, out var filteredTranscript))
            {
                _logger.Info($"Transcript suppressed as silence or marker-only output. raw='{transcript.Replace(Environment.NewLine, "\\n", StringComparison.Ordinal)}'");
                UpdateTray(() => _notifyIcon.Text = "MurmurKey");
                return;
            }

            _logger.Info($"Transcript accepted for paste. raw_length={transcript.Length}, filtered_length={filteredTranscript.Length}");
            var transcriptToPaste = filteredTranscript;
            _logger.Info($"Transcript filtered_for_paste='{EscapeForLog(transcriptToPaste)}'");
            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Pasting");
            await _pasteService.PasteTextAsync(transcriptToPaste, CancellationToken.None);
            _logger.Info("Transcript pasted into focused application.");
            UpdateTray(() => _notifyIcon.Text = "MurmurKey");
        }
        catch (Exception ex)
        {
            _logger.Error("Processing recording failed.", ex);
            ShowError(ex.Message);
        }
        finally
        {
            try
            {
                if (File.Exists(audioPath))
                {
                    File.Delete(audioPath);
                    _logger.Info($"Temporary audio deleted. path='{audioPath}'");
                }
            }
            catch
            {
                _logger.Error($"Failed to delete temporary audio file '{audioPath}'.");
            }

            UpdateTray(() => _notifyIcon.Text = "MurmurKey");
            _transcriptionGate.Release();
        }
    }

    private void ShowStatus(string message, bool balloon = false)
    {
        UpdateTray(() =>
        {
            _notifyIcon.Text = TrimTooltip(message);
            if (balloon)
            {
                _notifyIcon.ShowBalloonTip(1200, "MurmurKey", message, ToolTipIcon.Info);
            }
        });
    }

    private void ShowError(string message)
    {
        UpdateTray(() =>
        {
            _notifyIcon.Text = "MurmurKey - Error";
            _notifyIcon.ShowBalloonTip(2500, "MurmurKey Error", message, ToolTipIcon.Error);
        });
    }

    private static string TrimTooltip(string text)
    {
        const int limit = 63;
        return text.Length <= limit ? text : text[..limit];
    }

    private static string EscapeForLog(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private HotkeyGesture GetCurrentHotkey()
    {
        return HotkeyGesture.Parse(_settings.Hotkey);
    }

    private AppSettings ValidateSettings(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.WhisperExecutablePath)
            || string.Equals(settings.WhisperExecutablePath, AppSettings.LegacyWhisperExecutablePath, StringComparison.OrdinalIgnoreCase))
        {
            settings.WhisperExecutablePath = WhisperRuntimeCatalog.GetDefaultExecutablePath();
        }

        settings.SelectedModel = WhisperModelCatalog.Normalize(settings.SelectedModel);
        if (string.IsNullOrWhiteSpace(settings.WhisperModelPath)
            || Path.GetFileName(settings.WhisperModelPath).StartsWith("ggml-", StringComparison.OrdinalIgnoreCase))
        {
            settings.WhisperModelPath = WhisperModelCatalog.GetDefaultPath(settings.SelectedModel);
        }

        try
        {
            _ = HotkeyGesture.Parse(settings.Hotkey);
        }
        catch
        {
            settings.Hotkey = new AppSettings().Hotkey;
        }

        settings.SampleRate = Math.Clamp(settings.SampleRate, 8000, 48000);
        settings.Channels = Math.Clamp(settings.Channels, 1, 2);
        settings.ThreadCount = Math.Clamp(settings.ThreadCount, 1, 64);
        return settings;
    }

    private async Task StartRecordingAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(RecordingStartDelayMs, cancellationToken);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            var hotkey = GetCurrentHotkey();
            if (!hotkey.MatchesCurrentState() || !hotkey.IsPrimaryKeyDown())
            {
                _logger.Info("Recording start skipped because the hotkey was no longer held after the delay.");
                DisposePendingRecordingStart();
                return;
            }

            StartRecording();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.Error("Delayed recording start failed.", ex);
            ShowError(ex.Message);
        }
    }

    private void UpdateTray(Action action)
    {
        _uiContext.Post(_ => action(), null);
    }

    private async Task EnsureModelReadyAsync()
    {
        try
        {
            var runtimeAvailability = await EnsureRuntimeReadyForUseAsync();
            _settings.WhisperExecutablePath = runtimeAvailability.ExecutablePath;
            var modelAvailability = await EnsureModelReadyForUseAsync();
            _settings.WhisperModelPath = modelAvailability.ModelPath;
            _settingsStore.Save(_settings);
            _logger.Info($"Runtime ready. path='{runtimeAvailability.ExecutablePath}', downloaded={runtimeAvailability.Downloaded}");
            _logger.Info($"Model ready. selected_model='{modelAvailability.ModelName}', path='{modelAvailability.ModelPath}', downloaded={modelAvailability.Downloaded}");
        }
        catch (Exception ex)
        {
            _logger.Error("Model initialization failed.", ex);
            ShowError(ex.Message);
        }
    }

    private async Task<ModelAvailabilityResult> EnsureModelReadyForUseAsync()
    {
        return await GetOrStartModelPreparationAsync();
    }

    private async Task<WhisperRuntimeResult> EnsureRuntimeReadyForUseAsync()
    {
        return await GetOrStartRuntimePreparationAsync();
    }

    private void CancelPendingRecordingStart()
    {
        if (_pendingRecordingStart is null)
        {
            return;
        }

        _pendingRecordingStart.Cancel();
        DisposePendingRecordingStart();
    }

    private void DisposePendingRecordingStart()
    {
        if (_pendingRecordingStart is null)
        {
            return;
        }

        _pendingRecordingStart.Dispose();
        _pendingRecordingStart = null;
    }

    private bool IsAssetPreparationInProgress()
    {
        lock (_runtimePreparationSync)
        {
            if (_runtimePreparationTask is { IsCompleted: false })
            {
                return true;
            }
        }

        lock (_modelPreparationSync)
        {
            return _modelPreparationTask is { IsCompleted: false };
        }
    }

    private Task<WhisperRuntimeResult> GetOrStartRuntimePreparationAsync()
    {
        lock (_runtimePreparationSync)
        {
            if (_runtimePreparationTask is { IsCompleted: false } activeTask)
            {
                return activeTask;
            }

            if (File.Exists(_settings.WhisperExecutablePath))
            {
                _runtimePreparationTask = Task.FromResult(new WhisperRuntimeResult(_settings.WhisperExecutablePath, Downloaded: false));
                return _runtimePreparationTask;
            }

            _runtimePreparationTask = DownloadRuntimeAsync();
            return _runtimePreparationTask;
        }
    }

    private Task<ModelAvailabilityResult> GetOrStartModelPreparationAsync()
    {
        lock (_modelPreparationSync)
        {
            if (_modelPreparationTask is { IsCompleted: false } activeTask)
            {
                return activeTask;
            }

            if (File.Exists(_settings.WhisperModelPath))
            {
                _modelPreparationTask = Task.FromResult(new ModelAvailabilityResult(_settings.SelectedModel, _settings.WhisperModelPath, Downloaded: false));
                return _modelPreparationTask;
            }

            _modelPreparationTask = DownloadModelAsync();
            return _modelPreparationTask;
        }
    }

    private async Task<WhisperRuntimeResult> DownloadRuntimeAsync()
    {
        ShowStatus("Downloading speech engine...", balloon: true);
        try
        {
            var runtimeAvailability = await _runtimeDownloader.EnsureRuntimeExistsAsync(_settings, CancellationToken.None);
            if (runtimeAvailability.Downloaded)
            {
                ShowStatus("Speech engine download finished.", balloon: true);
            }

            return runtimeAvailability;
        }
        finally
        {
            lock (_runtimePreparationSync)
            {
                if (_runtimePreparationTask is { IsCompleted: true })
                {
                    _runtimePreparationTask = null;
                }
            }
        }
    }

    private async Task<ModelAvailabilityResult> DownloadModelAsync()
    {
        ShowStatus($"Downloading {_settings.SelectedModel} model...", balloon: true);
        try
        {
            var modelAvailability = await _modelDownloader.EnsureModelExistsAsync(_settings, CancellationToken.None);
            if (modelAvailability.Downloaded)
            {
                ShowStatus($"{modelAvailability.ModelName} model download finished.", balloon: true);
            }

            return modelAvailability;
        }
        finally
        {
            lock (_modelPreparationSync)
            {
                if (_modelPreparationTask is { IsCompleted: true })
                {
                    _modelPreparationTask = null;
                }
            }
        }
    }
}
