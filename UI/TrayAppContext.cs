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
    private readonly TrayStatusIcons _trayIcons = new();
    private AppActivity _activity = AppActivity.Preparing;
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly WhisperTranscriber _transcriber;
    private readonly WhisperRuntimeDownloader _runtimeDownloader;
    private readonly WhisperModelDownloader _modelDownloader;
    private readonly NotificationSoundPlayer _soundPlayer = new();
    private readonly ClipboardPasteService _pasteService;
    private readonly OperationGate _transcriptionGate = new();
    private readonly ApplicationLifetime _applicationLifetime = new();
    private readonly SynchronizationContext _uiContext;
    private readonly object _runtimePreparationSync = new();
    private readonly object _modelPreparationSync = new();
    private AppSettings _settings;
    private readonly DictationHistory _history;
    private DashboardForm? _dashboard;
    private long _recordingStarted;
    private string _dashboardStatus = "Starting speech engine...";
    private RecordingSession? _recording;
    private bool _hotkeyActive;
    private bool _ignoreHotkeyUntilRelease;
    private string? _runtimePreparationPath;
    private string? _modelPreparationPath;
    private CancellationTokenSource? _pendingRecordingStart;
    private Task<WhisperRuntimeResult>? _runtimePreparationTask;
    private Task<ModelAvailabilityResult>? _modelPreparationTask;
    private bool _shutdownStarted;
    private bool _shutdownCompleted;
    private bool _disposed;

    public TrayAppContext()
    {
        _transcriber = new WhisperTranscriber(_logger);
        _runtimeDownloader = new WhisperRuntimeDownloader(_logger);
        _modelDownloader = new WhisperModelDownloader(_logger);
        _pasteService = new ClipboardPasteService(_logger);
        _settings = _settingsStore.Load();
        _settings = ValidateSettings(_settings);
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _history = new DictationHistory(Path.Combine(_settingsStore.DirectoryPath, "history.json"));
        if (_history.LoadError is not null)
            _logger.Error("Could not load dictation history; original file preserved.", _history.LoadError);
        // Install the hook before showing the tray icon so a hook failure cannot leave a ghost icon.
        _keyboardHook = new GlobalKeyboardHook();
        _keyboardHook.KeyDown += OnGlobalKeyDown;
        _keyboardHook.KeyUp += OnGlobalKeyUp;
        _notifyIcon = new NotifyIcon
        {
            Icon = _trayIcons[_activity],
            Text = "MurmurKey",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };
        _notifyIcon.DoubleClick += (_, _) => OpenDashboard();

        _logger.Info($"Application started. settings='{_settingsStore.FilePath}', logs='{_logger.DirectoryPath}', hotkey='{GetCurrentHotkey()}', model='{_settings.SelectedModel}'");
        if (_settingsStore.LoadError is not null)
        {
            _logger.Error($"Could not read settings; using defaults. preserved_copy='{_settingsStore.PreservedCorruptFilePath}'", _settingsStore.LoadError);
            ShowError($"Settings file could not be read, so defaults are in use. A copy was kept at {_settingsStore.PreservedCorruptFilePath ?? "(copy failed)"}.");
        }
        else
        {
            ShowStatus("Checking speech engine...", activity: AppActivity.Preparing);
        }

        _applicationLifetime.Track(EnsureModelReadyAsync(announceReady: true));
        OpenDashboard();
    }

    protected override void ExitThreadCore()
    {
        if (_shutdownCompleted)
        {
            base.ExitThreadCore();
            return;
        }

        _ = ShutdownAndExitAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _applicationLifetime.Dispose();
            _keyboardHook.Dispose();
            CancelPendingRecordingStart();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _trayIcons.Dispose();
            _dashboard?.Dispose();
            DisposeRecording();
            _transcriptionGate.Dispose();
            _logger.Info("Application shutting down.");
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open MurmurKey", null, (_, _) => RunMenuAction("Open MurmurKey", OpenDashboard));
        menu.Items.Add("Settings...", null, (_, _) => RunMenuAction("Settings", OpenSettings));
        menu.Items.Add("Open Config File", null, (_, _) => RunMenuAction("Open config file", OpenConfigFile));
        menu.Items.Add("Open Logs Folder", null, (_, _) => RunMenuAction("Open logs folder", OpenLogsFolder));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        return menu;
    }

    private void RunMenuAction(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _logger.Error($"Menu action failed. action='{name}'", ex);
            ShowError(ex.Message);
        }
    }

    private void OpenDashboard()
    {
        if (_dashboard is null || _dashboard.IsDisposed)
        {
            _dashboard = new DashboardForm(_history, OpenSettings, ex =>
            {
                _logger.Error("Dashboard action failed.", ex);
                ShowError(ex.Message);
            });
        }
        _dashboard.SetHotkey(GetCurrentHotkey().ToDisplayString());
        _dashboard.SetStatus(GetDashboardStatus(), GetDashboardActivity());
        _dashboard.Show();
        if (_dashboard.WindowState == FormWindowState.Minimized) _dashboard.WindowState = FormWindowState.Normal;
        _dashboard.Activate();
    }

    private string GetDashboardStatus() => _history.LoadError is null
        ? _dashboardStatus
        : "History unavailable. Original file preserved; repair history.json or clear history to start again.";

    private AppActivity GetDashboardActivity() => _history.LoadError is null ? _activity : AppActivity.Attention;

    private void DashboardStatus(string status, AppActivity? activity = null)
    {
        UpdateTray(() =>
        {
            ApplyActivity(activity);
            _dashboardStatus = status;
            if (_dashboard is { IsDisposed: false }) _dashboard.SetStatus(GetDashboardStatus(), GetDashboardActivity());
        });
    }

    // UI thread only. Null keeps the current activity (used for transient notices).
    private void ApplyActivity(AppActivity? activity)
    {
        if (activity is not { } next || next == _activity)
        {
            return;
        }

        _activity = next;
        _notifyIcon.Icon = _trayIcons[next];
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_settings.Clone());
        if (form.ShowDialog() == DialogResult.OK)
        {
            _settings = ValidateSettings(form.UpdatedSettings);
            _settingsStore.Save(_settings);
            _logger.Info($"Settings saved. hotkey='{_settings.Hotkey}', selected_model='{_settings.SelectedModel}', model_path='{_settings.WhisperModelPath}', auto_download={_settings.AutoDownloadModel}");
            if (_dashboard is { IsDisposed: false }) _dashboard.SetHotkey(GetCurrentHotkey().ToDisplayString());
            ShowStatus($"Settings saved. Hold {GetCurrentHotkey().ToDisplayString()} to dictate.", balloon: true);
            _applicationLifetime.Track(EnsureModelReadyAsync(announceReady: false));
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
        if (_shutdownStarted || _recording is not null || _hotkeyActive || _pendingRecordingStart is not null || _ignoreHotkeyUntilRelease)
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
                _ignoreHotkeyUntilRelease = true;
                return;
            }

            _logger.Info($"Hotkey pressed. Waiting {RecordingStartDelayMs}ms before recording.");
            _pendingRecordingStart = CancellationTokenSource.CreateLinkedTokenSource(_applicationLifetime.Token);
            _applicationLifetime.Track(StartRecordingAfterDelayAsync(_pendingRecordingStart.Token));
        }
    }

    private void OnGlobalKeyUp(object? sender, GlobalKeyEventArgs e)
    {
        if (_ignoreHotkeyUntilRelease && GetCurrentHotkey().ContainsVirtualKey(e.VirtualKeyCode))
        {
            _ignoreHotkeyUntilRelease = false;
        }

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

        if (_shutdownStarted || _applicationLifetime.Token.IsCancellationRequested)
        {
            return;
        }

        if (_transcriptionGate.IsBusy)
        {
            ShowStatus("Still transcribing the previous clip.", balloon: true);
            _ignoreHotkeyUntilRelease = true;
            return;
        }

        var filePath = Path.Combine(Path.GetTempPath(), $"windows-ptt-{DateTime.Now:yyyyMMdd-HHmmssfff}.wav");
        RecordingSession? session = null;
        try
        {
            session = new RecordingSession(filePath, _settings.SampleRate, _settings.Channels);
            session.Stopped += OnRecordingStopped;
            session.Start();
        }
        catch (Exception ex)
        {
            if (session is not null)
            {
                session.Stopped -= OnRecordingStopped;
                session.Dispose();
            }

            CleanupTemporaryFile(filePath);
            _ignoreHotkeyUntilRelease = true;
            _logger.Error("Could not start recording.", ex);
            ShowError($"Could not start the microphone. Check that one is connected and that microphone access is allowed in Windows privacy settings. ({ex.Message})");
            return;
        }

        _recordingStarted = Stopwatch.GetTimestamp();
        DashboardStatus("Listening... Release your shortcut to transcribe.", AppActivity.Listening);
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
        DashboardStatus("Transcribing... Your result will appear shortly.", AppActivity.Transcribing);
        _recording?.Stop();
        UpdateTray(() => _notifyIcon.Text = "MurmurKey - Processing");
    }

    private void OnRecordingStopped(object? sender, NAudio.Wave.StoppedEventArgs e)
    {
        if (sender is not RecordingSession session)
        {
            return;
        }

        session.Stopped -= OnRecordingStopped;
        _recording = null;
        // The device can stop on its own (unplugged, driver error) while the key is still held;
        // clear the active flag so the next press is not ignored forever.
        _hotkeyActive = false;
        _logger.Info($"Recording stopped. path='{session.OutputPath}', exception_present={e.Exception is not null}");

        if (e.Exception is not null)
        {
            _logger.Error("Recording stopped with an error.", e.Exception);
            CleanupTemporaryFile(session.OutputPath);
            if (!_shutdownStarted)
            {
                ShowError(e.Exception.Message);
            }
            return;
        }

        _applicationLifetime.Track(ProcessRecordingAsync(session.OutputPath, _recordingStarted));
    }

    private async Task ProcessRecordingAsync(string audioPath, long started)
    {
        try
        {
            using var gateLease = await _transcriptionGate.EnterAsync(_applicationLifetime.Token);

            if (IsAssetPreparationInProgress())
            {
                _logger.Info("Recording rejected because application assets are still downloading.");
                ShowStatus("Speech engine is still downloading. Please wait.", balloon: true);
                return;
            }

            while (!await PrepareAssetsAsync())
            {
                // Settings changed while assets were being prepared; prepare for the new ones.
            }

            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Transcribing");
            var transcript = await _transcriber.TranscribeAsync(_settings, audioPath, _applicationLifetime.Token);
            if (!TranscriptFilter.TryGetPasteableText(transcript, out var filteredTranscript))
            {
                DashboardStatus($"No speech detected. Hold {GetCurrentHotkey().ToDisplayString()} and speak to try again.", AppActivity.Ready);
                _logger.Info($"Transcript suppressed as silence or marker-only output. raw='{transcript.Replace(Environment.NewLine, "\\n", StringComparison.Ordinal)}'");
                UpdateTray(() => _notifyIcon.Text = "MurmurKey");
                return;
            }

            _logger.Info($"Transcript accepted for paste. raw_length={transcript.Length}, filtered_length={filteredTranscript.Length}");
            _logger.Info($"Transcript filtered_for_paste='{EscapeForLog(filteredTranscript)}'");
            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Pasting");
            var pasted = false;
            try
            {
                await _pasteService.PasteTextAsync(filteredTranscript, _applicationLifetime.Token);
                pasted = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.Error("Paste failed; transcript kept in history.", ex);
                ShowError($"Could not paste the transcript ({ex.Message}). It was saved in MurmurKey history so you can copy it from there.");
            }
            finally
            {
                var result = new DictationResult(DateTimeOffset.Now, filteredTranscript, Stopwatch.GetElapsedTime(started).TotalSeconds, pasted);
                UpdateTray(() =>
                {
                    try
                    {
                        _history.Add(result);
                        if (_dashboard is { IsDisposed: false }) _dashboard.RefreshResults(selectLatest: true);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error("Could not save dictation history.", ex);
                        ShowError("Transcript could not be saved to history: " + ex.Message);
                    }
                });
            }
            if (!pasted)
            {
                return;
            }

            _logger.Info("Transcript pasted into focused application.");
            DashboardStatus($"Ready. Hold {GetCurrentHotkey().ToDisplayString()} to dictate.", AppActivity.Ready);
            UpdateTray(() => _notifyIcon.Text = "MurmurKey");
        }
        catch (OperationCanceledException) when (_applicationLifetime.Token.IsCancellationRequested)
        {
            _logger.Info($"Recording processing cancelled. path='{audioPath}'");
        }
        catch (Exception ex)
        {
            _logger.Error("Processing recording failed.", ex);
            if (!_shutdownStarted)
            {
                ShowError(ex.Message);
            }
        }
        finally
        {
            CleanupTemporaryFile(audioPath);
        }
    }

    private void ShowStatus(string message, bool balloon = false, AppActivity? activity = null)
    {
        UpdateTray(() =>
        {
            ApplyActivity(activity);
            _notifyIcon.Text = TrimTooltip(message);
            _dashboardStatus = message;
            if (_dashboard is { IsDisposed: false }) _dashboard.SetStatus(GetDashboardStatus(), GetDashboardActivity());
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
            ApplyActivity(AppActivity.Attention);
            _notifyIcon.Text = "MurmurKey - Error";
            _dashboardStatus = "Needs attention: " + message;
            if (_dashboard is { IsDisposed: false }) _dashboard.SetStatus(_dashboardStatus, AppActivity.Attention);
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
            || IsManagedModelPath(settings.WhisperModelPath))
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

    // Paths inside MurmurKey's own Models folder follow the selected model; a custom model
    // elsewhere (often also named ggml-*.bin) is left alone.
    private static bool IsManagedModelPath(string path)
    {
        try
        {
            var managedDirectory = Path.GetDirectoryName(WhisperModelCatalog.GetDefaultPath(WhisperModelCatalog.DefaultModel));
            return string.Equals(
                Path.GetFullPath(Path.GetDirectoryName(path) ?? string.Empty).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(managedDirectory!).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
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
        if (_shutdownStarted)
        {
            return;
        }

        _uiContext.Post(_ =>
        {
            if (!_shutdownStarted && !_disposed)
            {
                action();
            }
        }, null);
    }

    private async Task EnsureModelReadyAsync(bool announceReady)
    {
        try
        {
            if (!await PrepareAssetsAsync())
            {
                return;
            }

            var ready = $"Ready. Hold {GetCurrentHotkey().ToDisplayString()} to dictate.";
            if (announceReady)
            {
                ShowStatus(ready, balloon: true, activity: AppActivity.Ready);
            }
            else
            {
                DashboardStatus(ready, AppActivity.Ready);
            }
        }
        catch (OperationCanceledException) when (_applicationLifetime.Token.IsCancellationRequested)
        {
            _logger.Info("Asset initialization cancelled.");
        }
        catch (Exception ex)
        {
            _logger.Error("Model initialization failed.", ex);
            ShowError(ex.Message);
        }
    }

    /// <summary>
    /// Ensures the runtime and model for the current settings exist. Returns false when the
    /// settings were replaced while waiting; the newer preparation then owns the result.
    /// </summary>
    private async Task<bool> PrepareAssetsAsync()
    {
        var settings = _settings;
        var runtimeAvailability = await GetOrStartRuntimePreparationAsync();
        var modelAvailability = await GetOrStartModelPreparationAsync();
        if (!ReferenceEquals(settings, _settings))
        {
            _logger.Info("Asset preparation finished for superseded settings; ignoring its result.");
            return false;
        }

        _logger.Info($"Runtime ready. path='{runtimeAvailability.ExecutablePath}', downloaded={runtimeAvailability.Downloaded}");
        _logger.Info($"Model ready. selected_model='{modelAvailability.ModelName}', path='{modelAvailability.ModelPath}', downloaded={modelAvailability.Downloaded}");
        if (!string.Equals(settings.WhisperExecutablePath, runtimeAvailability.ExecutablePath, StringComparison.Ordinal)
            || !string.Equals(settings.WhisperModelPath, modelAvailability.ModelPath, StringComparison.Ordinal))
        {
            settings.WhisperExecutablePath = runtimeAvailability.ExecutablePath;
            settings.WhisperModelPath = modelAvailability.ModelPath;
            _settingsStore.Save(settings);
        }

        return true;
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
                return string.Equals(_runtimePreparationPath, _settings.WhisperExecutablePath, StringComparison.OrdinalIgnoreCase)
                    ? activeTask
                    : RetryAfterAsync(activeTask, GetOrStartRuntimePreparationAsync);
            }

            _runtimePreparationPath = _settings.WhisperExecutablePath;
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
                return string.Equals(_modelPreparationPath, _settings.WhisperModelPath, StringComparison.OrdinalIgnoreCase)
                    ? activeTask
                    : RetryAfterAsync(activeTask, GetOrStartModelPreparationAsync);
            }

            _modelPreparationPath = _settings.WhisperModelPath;
            if (File.Exists(_settings.WhisperModelPath))
            {
                _modelPreparationTask = Task.FromResult(new ModelAvailabilityResult(_settings.SelectedModel, _settings.WhisperModelPath, Downloaded: false));
                return _modelPreparationTask;
            }

            _modelPreparationTask = DownloadModelAsync();
            return _modelPreparationTask;
        }
    }

    // A download for a path the user has since changed is allowed to finish (the downloaders
    // share temp locations), then preparation restarts for the current settings.
    private static async Task<T> RetryAfterAsync<T>(Task previous, Func<Task<T>> restart)
    {
        try
        {
            await previous;
        }
        catch
        {
            // The superseded preparation's failure is not relevant to the new settings.
        }

        return await restart();
    }

    private async Task<WhisperRuntimeResult> DownloadRuntimeAsync()
    {
        ShowStatus("Downloading speech engine...", balloon: true, activity: AppActivity.Preparing);
        var runtimeAvailability = await _runtimeDownloader.EnsureRuntimeExistsAsync(_settings.Clone(), _applicationLifetime.Token);
        if (runtimeAvailability.Downloaded)
        {
            ShowStatus("Speech engine download finished.", balloon: true);
        }

        return runtimeAvailability;
    }

    private async Task<ModelAvailabilityResult> DownloadModelAsync()
    {
        ShowStatus($"Downloading {_settings.SelectedModel} model...", balloon: true, activity: AppActivity.Preparing);
        var modelAvailability = await _modelDownloader.EnsureModelExistsAsync(_settings.Clone(), _applicationLifetime.Token);
        if (modelAvailability.Downloaded)
        {
            ShowStatus($"{modelAvailability.ModelName} model download finished.", balloon: true);
        }

        return modelAvailability;
    }

    private async Task ShutdownAndExitAsync()
    {
        if (_shutdownStarted)
        {
            return;
        }

        _shutdownStarted = true;
        _keyboardHook.KeyDown -= OnGlobalKeyDown;
        _keyboardHook.KeyUp -= OnGlobalKeyUp;
        CancelPendingRecordingStart();
        _applicationLifetime.Cancel();

        try
        {
            if (_recording is not null)
            {
                var recording = _recording;
                _hotkeyActive = false;
                _logger.Info("Shutdown requested while recording. Stopping recording.");
                recording.Stop();
                await recording.Completion;
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to stop the active recording during shutdown.", ex);
            DisposeRecording();
        }
        finally
        {
            await _applicationLifetime.CancelAndWaitAsync();
            _shutdownCompleted = true;
            base.ExitThreadCore();
        }
    }

    private void DisposeRecording()
    {
        if (_recording is null)
        {
            return;
        }

        var outputPath = _recording.OutputPath;
        _recording.Stopped -= OnRecordingStopped;
        _recording.Dispose();
        _recording = null;
        CleanupTemporaryFile(outputPath);
    }

    private void CleanupTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                _logger.Info($"Temporary file deleted. path='{path}'");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to delete temporary file '{path}'.", ex);
        }
    }
}
