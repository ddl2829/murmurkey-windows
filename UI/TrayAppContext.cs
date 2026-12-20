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
    // A press shorter than this is a tap: it is never transcribed, and two in a row start hands-free mode.
    private const int TapMaxMs = 300;
    private const int DoubleTapWindowMs = 400;
    private const string ExitSignalName = @"Local\MurmurKey.Exit";
    private static readonly TimeSpan MaxRecordingDuration = TimeSpan.FromMinutes(30);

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
    private string _dashboardStatus = "Starting speech engine...";
    private readonly WindowScreenshotService _screenshots;
    private readonly System.Windows.Forms.Timer _maxRecordingTimer = new() { Interval = (int)MaxRecordingDuration.TotalMilliseconds };
    // After the wake microphone fails, try to reopen it quietly until it works or wake is turned off.
    private readonly System.Windows.Forms.Timer _wakeRetryTimer = new() { Interval = 5000 };
    private readonly EventWaitHandle _exitSignal;
    private readonly RegisteredWaitHandle _exitSignalRegistration;
    private TranscriptionOverlay? _overlay;
    private TranscriptDictionary _dictionary;
    private DictationSession? _dictation;
    private WakeWordListener? _wakeListener;
    private bool _modelReady;
    // Recordings handed to ProcessRecordingAsync that have not been delivered yet.
    private int _finalizing;
    private bool _hotkeyActive;
    private bool _ignoreHotkeyUntilRelease;
    private long _hotkeyPressedAt;
    private long _lastTapReleasedAt;
    private bool _startHandsFreeWhenStopped;
    private bool _screenshotKeyDown;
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
        _dictionary = new TranscriptDictionary(_settings.Dictionary);
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _screenshots = new WindowScreenshotService(Path.Combine(_settingsStore.DirectoryPath, "Screenshots"));
        _wakeRetryTimer.Tick += (_, _) =>
        {
            if (!_settings.WakePhrase || _shutdownStarted || _wakeListener is not null)
            {
                _wakeRetryTimer.Stop();
                return;
            }

            UpdateWakeListener(quiet: true);
            if (_wakeListener is not null)
            {
                _wakeRetryTimer.Stop();
                DashboardStatus($"Ready. Hold {GetCurrentHotkey().ToDisplayString()} to dictate.", AppActivity.Ready);
            }
        };
        _maxRecordingTimer.Tick += (_, _) =>
        {
            _maxRecordingTimer.Stop();
            if (_dictation is not null && !_dictation.Discard)
            {
                _logger.Info($"Recording reached the {MaxRecordingDuration.TotalMinutes:N0}-minute limit. Stopping.");
                StopRecording();
            }
        };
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
        // Lets the installer close a running copy gracefully before starting the new build.
        _exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignalName);
        _exitSignalRegistration = ThreadPool.RegisterWaitForSingleObject(_exitSignal, (_, _) => _uiContext.Post(_ =>
        {
            _logger.Info("Exit requested by another process (install or restart).");
            ExitThread();
        }, null), null, Timeout.Infinite, executeOnlyOnce: true);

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
            StopWakeListener();
            _transcriber.Dispose();
            _exitSignalRegistration.Unregister(null);
            _exitSignal.Dispose();
            _keyboardHook.Dispose();
            _maxRecordingTimer.Dispose();
            _wakeRetryTimer.Dispose();
            _overlay?.Dispose();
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
            _dictionary = new TranscriptDictionary(_settings.Dictionary);
            _settingsStore.Save(_settings);
            _logger.Info($"Settings saved. hotkey='{_settings.Hotkey}', selected_model='{_settings.SelectedModel}', model_path='{_settings.WhisperModelPath}', auto_download={_settings.AutoDownloadModel}, microphone='{_settings.MicrophoneName}', keep_model_loaded={_settings.KeepModelLoaded}, live_preview={_settings.LivePreview}, dictionary_rules={_settings.Dictionary.Count}, vocabulary_terms={_settings.Vocabulary.Count}, spoken_commands={_settings.SpokenCommands}, wake_phrase={_settings.WakePhrase}, wake_start='{_settings.WakeStartPhrase}', wake_stop='{_settings.WakeStopPhrase}'");
            StopWakeListener();
            // The wake listener waits until the model for the new settings is prepared and warm.
            _modelReady = false;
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
        if (_shutdownStarted || e.Injected)
        {
            return;
        }

        var hotkey = GetCurrentHotkey();
        if (_dictation is { HandsFree: true, Discard: false } && !_hotkeyActive)
        {
            HandleHandsFreeKeyDown(e, hotkey);
            return;
        }

        if (_ignoreHotkeyUntilRelease || (Keys)e.VirtualKeyCode != hotkey.Key || !hotkey.MatchesCurrentState())
        {
            return;
        }

        if (_lastTapReleasedAt != 0 && Stopwatch.GetElapsedTime(_lastTapReleasedAt).TotalMilliseconds <= DoubleTapWindowMs)
        {
            _lastTapReleasedAt = 0;
            _ignoreHotkeyUntilRelease = true;
            CancelPendingRecordingStart();
            if (_dictation is not null)
            {
                // The first tap's recording is still shutting down; start once it has.
                _startHandsFreeWhenStopped = true;
                return;
            }

            StartHandsFree();
            return;
        }

        if (_dictation is not null || _hotkeyActive || _pendingRecordingStart is not null)
        {
            return;
        }

        if (IsAssetPreparationInProgress())
        {
            _logger.Info("Hotkey ignored because application assets are still downloading.");
            ShowStatus("Speech engine is still downloading. Please wait.", balloon: true);
            _ignoreHotkeyUntilRelease = true;
            return;
        }

        _hotkeyPressedAt = Stopwatch.GetTimestamp();
        _logger.Info($"Hotkey pressed. Waiting {RecordingStartDelayMs}ms before recording.");
        _pendingRecordingStart = CancellationTokenSource.CreateLinkedTokenSource(_applicationLifetime.Token);
        _applicationLifetime.Track(StartRecordingAfterDelayAsync(_pendingRecordingStart.Token));
    }

    private void HandleHandsFreeKeyDown(GlobalKeyEventArgs e, HotkeyGesture hotkey)
    {
        if (e.VirtualKeyCode == NativeMethods.VK_RMENU && hotkey.Key != Keys.RMenu)
        {
            // Swallowed so the focused app does not open its menu bar.
            e.Handled = true;
            if (!_screenshotKeyDown)
            {
                _screenshotKeyDown = true;
                TakeScreenshot();
            }

            return;
        }

        if (!_ignoreHotkeyUntilRelease && (Keys)e.VirtualKeyCode == hotkey.Key && hotkey.MatchesCurrentState())
        {
            _ignoreHotkeyUntilRelease = true;
            _logger.Info("Hotkey pressed in hands-free mode. Stopping recording.");
            StopRecording();
        }
    }

    private void OnGlobalKeyUp(object? sender, GlobalKeyEventArgs e)
    {
        if (e.Injected)
        {
            return;
        }

        if (_screenshotKeyDown && e.VirtualKeyCode == NativeMethods.VK_RMENU)
        {
            _screenshotKeyDown = false;
            e.Handled = true;
            return;
        }

        var hotkey = GetCurrentHotkey();
        if (!hotkey.ContainsVirtualKey(e.VirtualKeyCode))
        {
            return;
        }

        _ignoreHotkeyUntilRelease = false;
        var isTap = false;
        if (_hotkeyPressedAt != 0)
        {
            isTap = Stopwatch.GetElapsedTime(_hotkeyPressedAt).TotalMilliseconds < TapMaxMs;
            _hotkeyPressedAt = 0;
            _lastTapReleasedAt = isTap ? Stopwatch.GetTimestamp() : 0;
        }

        if (_pendingRecordingStart is not null)
        {
            _logger.Info("Hotkey released before recording delay elapsed. Treating it as a tap.");
            CancelPendingRecordingStart();
            // The pending start may have kept the wake listener from restarting after a dictation.
            UpdateWakeListener();
            return;
        }

        if (!_hotkeyActive || _dictation is null)
        {
            return;
        }

        if (isTap)
        {
            _logger.Info("Hotkey tapped. Discarding the short recording.");
            _dictation.Discard = true;
        }
        else
        {
            _logger.Info("Hotkey released. Stopping recording.");
        }

        StopRecording();
    }

    private void StartHandsFree()
    {
        if (IsAssetPreparationInProgress())
        {
            _logger.Info("Hands-free mode ignored because application assets are still downloading.");
            ShowStatus("Speech engine is still downloading. Please wait.", balloon: true);
            return;
        }

        _logger.Info("Hotkey double-pressed. Starting hands-free recording.");
        StartRecording(handsFree: true);
    }

    private void StartRecording(bool handsFree, string? wakePrefix = null)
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

        // The listener would hear the dictation itself; it resumes once this clip is handled.
        StopWakeListener();
        RecordingSession? recording = null;
        try
        {
            var deviceNumber = MicrophoneCatalog.Resolve(MicrophoneCatalog.GetNames(), _settings.MicrophoneName, out var microphoneFound);
            if (!microphoneFound)
            {
                _logger.Info($"Selected microphone is not connected; using the Windows default. microphone='{_settings.MicrophoneName}'");
                ShowStatus($"\"{_settings.MicrophoneName}\" is not connected, so the Windows default microphone is recording.", balloon: true);
            }

            recording = new RecordingSession(deviceNumber, _settings.SampleRate, _settings.Channels);
            recording.Stopped += OnRecordingStopped;
            recording.Start();
        }
        catch (Exception ex)
        {
            if (recording is not null)
            {
                recording.Stopped -= OnRecordingStopped;
                recording.Dispose();
            }

            _ignoreHotkeyUntilRelease = true;
            _logger.Error("Could not start recording.", ex);
            ShowError($"Could not start the microphone. Check that one is connected and that microphone access is allowed in Windows privacy settings. ({ex.Message})");
            UpdateWakeListener();
            return;
        }

        var dictation = new DictationSession(recording, handsFree, _settings.Clone(), _transcriber, _dictionary, _logger, _applicationLifetime.Token, wakePrefix, new WakePhrase(_settings.WakeStopPhrase));
        dictation.StopPhraseHeard += () => UpdateTray(() =>
        {
            if (ReferenceEquals(_dictation, dictation) && !dictation.Discard)
            {
                _logger.Info("Stop phrase heard. Stopping hands-free recording.");
                StopRecording();
            }
        });
        dictation.PreviewChanged += text => UpdateTray(() =>
        {
            if (ReferenceEquals(_dictation, dictation)) Overlay.SetPreview(text);
        });
        _dictation = dictation;
        _hotkeyActive = !handsFree;
        var hotkeyName = GetCurrentHotkey().ToDisplayString();
        if (handsFree)
        {
            var screenshotHint = GetCurrentHotkey().Key == Keys.RMenu ? string.Empty : " · Right Alt: screenshot";
            var finish = wakePrefix is null ? $"Press {hotkeyName} to finish" : $"Say \"{_settings.WakeStopPhrase}\" or press {hotkeyName} to finish";
            DashboardStatus($"Hands-free listening... {finish}.", AppActivity.Listening);
            Overlay.ShowState(AppActivity.Listening, "Hands-free listening", finish + screenshotHint);
            if (wakePrefix is { Length: > 0 }) Overlay.SetPreview(wakePrefix);
        }
        else
        {
            DashboardStatus("Listening... Release your shortcut to transcribe.", AppActivity.Listening);
            Overlay.ShowState(AppActivity.Listening, "Listening", $"Release {hotkeyName} to transcribe · double-press for hands-free");
        }

        dictation.StartPreview();
        _maxRecordingTimer.Start();
        _logger.Info($"Recording started. hands_free={handsFree}, microphone='{(_settings.MicrophoneName.Length > 0 ? _settings.MicrophoneName : "Windows default")}', sample_rate={_settings.SampleRate}, channels={_settings.Channels}, live_preview={_settings.LivePreview}");
        UpdateTray(() => _notifyIcon.Text = "MurmurKey - Recording");
        _soundPlayer.PlayListeningCue();
    }

    /// <summary>
    /// Runs the wake phrase listener only while it is enabled, the model is ready, and MurmurKey is
    /// idle: not recording and not transcribing a clip.
    /// </summary>
    private void UpdateWakeListener(bool quiet = false)
    {
        var shouldListen = _settings.WakePhrase && _modelReady && !_shutdownStarted && !_disposed
            && _dictation is null && _pendingRecordingStart is null && _finalizing == 0 && !_transcriptionGate.IsBusy
            && !IsAssetPreparationInProgress();
        if (!shouldListen)
        {
            StopWakeListener();
            return;
        }

        if (_wakeListener is not null)
        {
            return;
        }

        WakeWordListener? created = null;
        try
        {
            var deviceNumber = MicrophoneCatalog.Resolve(MicrophoneCatalog.GetNames(), _settings.MicrophoneName, out _);
            // Vocabulary hints are left out: they are for dictation and could be misheard as the phrase.
            var settings = _settings.Clone();
            settings.Vocabulary = new();
            settings.Dictionary = new();
            var listener = created = new WakeWordListener(deviceNumber, new WakePhrase(settings.WakeStartPhrase), (path, token) => _transcriber.TranscribeAsync(settings, path, token, verbose: false), _logger);
            listener.Detected += after => UpdateTray(() => OnWakePhrase(listener, after));
            listener.Failed += error => UpdateTray(() => OnWakeListenerFailed(listener, error));
            listener.Start();
            _wakeListener = listener;
            _logger.Info("Listening for the wake phrase.");
        }
        catch (Exception ex)
        {
            // Release the device handle; each failed retry would otherwise leak one.
            created?.Dispose();
            // A retry is already running: stay quiet until the microphone is back.
            if (quiet || _wakeRetryTimer.Enabled) return;
            _logger.Error("Could not start listening for the wake phrase.", ex);
            ShowStatus($"Could not listen for \"{_settings.WakeStartPhrase}\". Check the microphone; MurmurKey will keep trying.", balloon: true, activity: AppActivity.Attention);
            _wakeRetryTimer.Start();
        }
    }

    private void OnWakeListenerFailed(WakeWordListener listener, Exception? error)
    {
        if (!ReferenceEquals(_wakeListener, listener)) return;
        _logger.Error("Wake phrase microphone stopped on its own.", error ?? new IOException("Capture stopped."));
        // Dropping the dead listener lets the next idle check open the microphone again.
        StopWakeListener();
        ShowStatus($"Stopped listening for \"{_settings.WakeStartPhrase}\". Check the microphone; MurmurKey will keep trying.", balloon: true, activity: AppActivity.Attention);
        _wakeRetryTimer.Start();
    }

    private void StopWakeListener()
    {
        if (_wakeListener is null) return;
        _wakeListener.Dispose();
        _wakeListener = null;
        _logger.Info("Stopped listening for the wake phrase.");
    }

    private void OnWakePhrase(WakeWordListener listener, string after)
    {
        if (!ReferenceEquals(_wakeListener, listener) || _dictation is not null || _pendingRecordingStart is not null || _transcriptionGate.IsBusy)
        {
            return;
        }

        _logger.Info("Wake phrase heard. Starting hands-free recording.");
        StartRecording(handsFree: true, wakePrefix: after);
        // The whole dictation, stop phrase included, fit in one breath: finish right away.
        if (new WakePhrase(_settings.WakeStopPhrase).IsIn(after))
        {
            _logger.Info("Stop phrase heard with the wake phrase. Stopping hands-free recording.");
            StopRecording();
        }
    }

    private TranscriptionOverlay Overlay => _overlay is { IsDisposed: false } ? _overlay : _overlay = new TranscriptionOverlay();

    private void StopRecording()
    {
        if (_dictation is null)
        {
            return;
        }

        _hotkeyActive = false;
        _maxRecordingTimer.Stop();
        _logger.Info("Recording stop requested.");
        if (_dictation.Discard)
        {
            Overlay.HideOverlay();
        }
        else
        {
            DashboardStatus("Transcribing... Your result will appear shortly.", AppActivity.Transcribing);
            Overlay.ShowState(AppActivity.Transcribing, "Transcribing", "Your text will be pasted where you were typing");
            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Processing");
        }

        _dictation.Recording.Stop();
    }

    private void TakeScreenshot()
    {
        if (_dictation is not { } dictation)
        {
            return;
        }

        var path = _screenshots.CreatePath();
        // Mark the split point now; capture after the hook callback returns, which must stay fast.
        dictation.AddScreenshot(path);
        _uiContext.Post(_ =>
        {
            System.Drawing.Bitmap bitmap;
            try
            {
                bitmap = WindowScreenshotService.CaptureForegroundWindow();
            }
            catch (Exception ex)
            {
                ScreenshotFailed(dictation, path, ex);
                return;
            }

            Overlay.Flash($"Screenshot {dictation.ScreenshotCount} saved");
            _logger.Info($"Screenshot captured. path='{path}', size={bitmap.Width}x{bitmap.Height}");
            _applicationLifetime.Track(Task.Run(() =>
            {
                using (bitmap)
                {
                    try
                    {
                        WindowScreenshotService.Save(bitmap, path);
                    }
                    catch (Exception ex)
                    {
                        UpdateTray(() => ScreenshotFailed(dictation, path, ex));
                    }
                }
            }));
        }, null);
    }

    private void ScreenshotFailed(DictationSession dictation, string path, Exception ex)
    {
        dictation.RemoveScreenshot(path);
        _logger.Error($"Screenshot failed. path='{path}'", ex);
        if (_overlay?.Visible == true) _overlay.Flash("Screenshot failed: " + ex.Message);
    }

    private void OnRecordingStopped(object? sender, NAudio.Wave.StoppedEventArgs e)
    {
        if (sender is not RecordingSession recording)
        {
            return;
        }

        recording.Stopped -= OnRecordingStopped;
        var dictation = _dictation;
        if (dictation is null || !ReferenceEquals(dictation.Recording, recording))
        {
            recording.Dispose();
            return;
        }

        _dictation = null;
        // The device can stop on its own (unplugged, driver error) while the key is still held;
        // clear the active flag so the next press is not ignored forever.
        _hotkeyActive = false;
        _maxRecordingTimer.Stop();
        _logger.Info($"Recording stopped. duration={recording.ToDuration(recording.Length).TotalSeconds:N1}s, screenshots={dictation.ScreenshotCount}, discard={dictation.Discard}, exception_present={e.Exception is not null}");

        if (e.Exception is not null)
        {
            _logger.Error("Recording stopped with an error.", e.Exception);
            if (!_shutdownStarted)
            {
                ShowError(e.Exception.Message);
            }

            // Keep what was recorded before the device failed.
            if (!dictation.Discard && !_shutdownStarted && recording.Length > 0)
            {
                _applicationLifetime.Track(ProcessRecordingAsync(dictation));
            }
            else
            {
                dictation.Dispose();
                Overlay.HideOverlay();
            }
        }
        else if (dictation.Discard || _shutdownStarted)
        {
            dictation.Dispose();
            if (!_shutdownStarted) DashboardStatus($"Ready. Hold {GetCurrentHotkey().ToDisplayString()} to dictate.", AppActivity.Ready);
        }
        else
        {
            _applicationLifetime.Track(ProcessRecordingAsync(dictation));
        }

        if (_startHandsFreeWhenStopped)
        {
            _startHandsFreeWhenStopped = false;
            StartHandsFree();
        }

        UpdateWakeListener();
    }

    private async Task ProcessRecordingAsync(DictationSession dictation)
    {
        using var ownedDictation = dictation;
        // Counted before the first await, so the wake listener stays off until delivery ends.
        _finalizing++;
        try
        {
            await dictation.StopPreviewAsync();
            using var gateLease = await _transcriptionGate.EnterAsync(_applicationLifetime.Token);

            while (!await PrepareAssetsAsync())
            {
                // Settings changed while assets were being prepared; prepare for the new ones.
            }

            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Transcribing");
            // Off the UI thread, which also runs the keyboard hook: long clips mean seconds of WAV and split work.
            var text = await Task.Run(() => dictation.TranscribeAsync(_applicationLifetime.Token));
            if (text.Length == 0)
            {
                DashboardStatus($"No speech detected. Hold {GetCurrentHotkey().ToDisplayString()} and speak to try again.", AppActivity.Ready);
                _logger.Info("Transcript suppressed as silence or marker-only output.");
                UpdateTray(() => _notifyIcon.Text = "MurmurKey");
                return;
            }

            _logger.Info($"Transcript accepted for paste. length={text.Length}, screenshots={dictation.ScreenshotCount}");
            _logger.Info($"Transcript filtered_for_paste='{EscapeForLog(text)}'");
            UpdateTray(() => _notifyIcon.Text = "MurmurKey - Pasting");
            var pasted = false;
            try
            {
                await _pasteService.PasteTextAsync(text, _applicationLifetime.Token);
                pasted = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.Error("Paste failed; transcript kept in history.", ex);
                ShowError($"Could not paste the transcript ({ex.Message}). It was saved in MurmurKey history so you can copy it from there.");
            }
            finally
            {
                var result = new DictationResult(DateTimeOffset.Now, text, Stopwatch.GetElapsedTime(dictation.StartedTimestamp).TotalSeconds, pasted);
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
            _logger.Info("Recording processing cancelled.");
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
            UpdateTray(() =>
            {
                // A new recording may already own the overlay.
                if (_dictation is null) _overlay?.HideOverlay();
                _finalizing--;
                UpdateWakeListener();
            });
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
        // A managed runtime from an earlier release moves to the current one, which is then downloaded.
        if (string.IsNullOrWhiteSpace(settings.WhisperExecutablePath)
            || string.Equals(settings.WhisperExecutablePath, AppSettings.LegacyWhisperExecutablePath, StringComparison.OrdinalIgnoreCase)
            || WhisperRuntimeCatalog.IsManagedExecutablePath(settings.WhisperExecutablePath))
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

        settings.MicrophoneName = settings.MicrophoneName?.Trim() ?? string.Empty;
        settings.Dictionary = (settings.Dictionary ?? new()).Where(entry => entry is not null && !string.IsNullOrWhiteSpace(entry.Heard)).ToList();
        foreach (var entry in settings.Dictionary)
        {
            entry.Replacement ??= string.Empty;
        }

        settings.Vocabulary = VocabularyPrompt.ParseTerms(string.Join(',', settings.Vocabulary ?? new()));
        settings.WakeStartPhrase = new WakePhrase(settings.WakeStartPhrase ?? string.Empty).IsEmpty ? WakePhrase.DefaultStart : settings.WakeStartPhrase!.Trim();
        settings.WakeStopPhrase = new WakePhrase(settings.WakeStopPhrase ?? string.Empty).IsEmpty ? WakePhrase.DefaultStop : settings.WakeStopPhrase!.Trim();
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

            StartRecording(handsFree: false);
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

            if (_settings.KeepModelLoaded)
            {
                DashboardStatus("Loading speech model...", AppActivity.Preparing);
            }

            await _transcriber.WarmUpAsync(_settings.Clone(), _applicationLifetime.Token);
            UpdateTray(() =>
            {
                _modelReady = true;
                UpdateWakeListener();
            });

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
            if (_dictation is not null)
            {
                var recording = _dictation.Recording;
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
        if (_dictation is null)
        {
            return;
        }

        _dictation.Recording.Stopped -= OnRecordingStopped;
        _dictation.Dispose();
        _dictation = null;
    }
}
