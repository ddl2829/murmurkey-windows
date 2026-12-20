# Historical Code Audit Snapshot

This snapshot records the working tree reviewed on 2026-11-28. It is not a current issue list or release certification: code and documentation have changed since then. Verify each finding against the current source before treating it as open. The "Fixed in this audit" section describes fixes made during that historical review.

## Needs a decision

| # | Severity | Finding | Where | Options |
| --- | --- | --- | --- | --- |
| 1 | High | Downloaded runtime zip and models are not hash-verified; models use Hugging Face `resolve/main` (a moving branch). `whisper-cli.exe` from the zip runs on every dictation. | `Config/WhisperRuntimeCatalog.cs`, `Config/WhisperModelCatalog.cs`, both downloaders | Pin SHA-256 per asset and a fixed model commit; verify while streaming before promote/extract. Needs the hash values collected once. |
| 2 | High | Keyboard hook runs on the UI thread, which also does synchronous file I/O (history, settings, logs) and opens the audio device. Stalls beyond `LowLevelHooksTimeout` lag system typing, and Windows can silently remove the hook. | `Interop/GlobalKeyboardHook.cs`, `UI/TrayAppContext.cs` | Dedicated hook thread with its own message loop that marshals events to the UI; move file I/O off the UI thread. |
| 3 | Medium | No single-instance guard. Two copies both hook, record, and paste (duplicate text) and race on settings/history. `requirements.md` lists the policy as undefined. | `Program.cs` | Named mutex; second launch exits quietly or brings the first instance's dashboard forward. |
| 4 | Medium | Transcripts are written to logs (up to three times per dictation, including rejected "silence" output); logs are kept indefinitely and survive Clear history. The confirmation dialog now says so. | `ClipboardPasteService.cs`, `WhisperTranscriber.cs`, `TrayAppContext.cs` | Log lengths only by default; transcript text behind a diagnostic switch; log retention limit. See `privacy-security.md` "Immediate concern". |
| 5 | Medium | Paste goes to whatever window has focus when transcription finishes, possibly seconds after release. Elevated targets silently drop injected input but history records `pasted=true`. | `ClipboardPasteService.cs` | Record the foreground window at key release; if it changed, or is elevated, skip the paste and leave a "copied, not pasted" notice. |
| 6 | Medium | Runtime download ignores the auto-download opt-out, and downloads start without consent, size, or progress. Conflicts with the "explicit user-initiated network use" invariant. | `WhisperRuntimeDownloader.cs`, `TrayAppContext.cs` | Apply the opt-out to the runtime; first-run consent with sizes and progress/cancel. |
| 7 | Medium | A custom whisper executable path that does not exist triggers a full default-runtime download (replacing the install folder) and then fails, on every dictation. Settings Save does no path validation. | `WhisperRuntimeDownloader.cs`, `UI/SettingsForm.cs` | Fail fast for non-default paths; validate paths and a non-blank argument template in the form. |
| 8 | Medium | With the default Right Ctrl hotkey, holding it >100 ms during an ordinary shortcut (RCtrl+C) starts a recording; the hotkey is never suppressed. Any plain key (letters, Space) can be chosen as the hotkey. Modifier matching is "at least", so F8 also fires on Ctrl+F8; injected keys are not ignored. | `TrayAppContext.cs`, `HotkeyGesture.cs`, `SettingsForm.cs` | Cancel on any other key during the hold; restrict or warn on typing keys; exact modifier matching; ignore `LLKHF_INJECTED`. |
| 9 | Medium | No startup sweep for temp WAV/TXT files left by a crash, kill, or logoff (`%TEMP%\windows-ptt-*`). | `TrayAppContext.cs`, `WhisperTranscriber.cs` | MurmurKey-owned temp folder swept at startup. |
| 10 | Low | Previous clipboard is not restored. | `ClipboardPasteService.cs` | Restore after a delay once the target has read the clipboard. |
| 11 | Low | "No speech detected" is shown only in the dashboard; no cue or balloon. A failed download has no Retry action, and the next dictation silently waits on a multi-minute download. | `TrayAppContext.cs` | Short cue/balloon; dashboard Retry; block dictation until assets are ready. |
| 12 | Low | Microphone is device index 0, not the system default (`WAVE_MAPPER`, -1); no device selection; no watchdog if `RecordingStopped` never fires after an unplug. | `RecordingSession.cs` | `DeviceNumber = -1` plus device picker; stop watchdog. |
| 13 | Low | No per-monitor DPI mode; forms use fixed pixel layouts and blur on mixed-DPI setups. | `WindowsPtt.csproj`, forms | `ApplicationHighDpiMode=PerMonitorV2`, then verify layouts. |
| 14 | Low | Settings have no schema version; the saved default runtime path pins `v1.8.4`, so a `ReleaseVersion` bump never upgrades an existing install. | `Config/`, `TrayAppContext.ValidateSettings` | Resolved: `ValidateSettings` moves any managed runtime path to the current release (`WhisperRuntimeCatalog.IsManagedExecutablePath`). |
| 15 | Low | Targets .NET 8, whose support ended 2026-11-10. | both `.csproj` files | Resolved: all projects target `net10.0-windows`. |
| 16 | Low | `dotnet test -c Release` likely fails (NETSDK1151): the app sets `SelfContained`/RID for all Release builds and the test project references it. Not verified. | `WindowsPtt.csproj` | Apply RID/self-contained only when publishing. |

## Maintainability notes

- `TrayAppContext` (~750 lines) mixes settings normalization, asset
  preparation, the recording state machine, history, and tray UI.
  `ValidateSettings` is the first candidate to move into `Config/` with tests.
- The two downloaders duplicate the HTTP-to-temp-file flow.
- `AppSettings.Clone()` copies fields by hand; new settings can be silently
  dropped.
- Legacy `windows-ptt-` prefixes remain in log and temp file names; line
  endings and BOMs are mixed and there is no `.gitattributes`.
- `ApplicationLifetimeTests` uses `[InlineData]` stage names that only appear in
  failure messages (identical runs).
- The Makefile only works from WSL, has no `test` target, and `make install` has
  no `.cmd` equivalent.
- `docs/screenshots/dashboard.png` should be recaptured after the hotkey
  display-name change is in a running build.

## Fixed in this audit

- Hotkey stayed dead after the microphone stopped on its own (`_hotkeyActive`
  was never reset).
- A failed microphone start leaked the device, a file handle, and a temp WAV,
  and showed a raw NAudio message.
- A logging I/O failure could escape the low-level keyboard hook and terminate
  the process; hook handlers are now guarded and logging is best-effort.
- `settings.json` was written non-atomically, and an unreadable file was
  silently replaced with defaults. Saves are now atomic, the unreadable file is
  copied to `settings.json.corrupt-<timestamp>`, and an error is shown.
- Settings were rewritten on every dictation; they are now saved only when the
  resolved paths change.
- Changing the model during a download kept using the old model, and late
  results could overwrite newer settings. In-flight preparation is now keyed by
  path, and superseded results are ignored.
- Custom `ggml-*.bin` model paths outside MurmurKey's Models folder were
  silently reset to the default.
- Transcripts entered Windows clipboard history and cloud clipboard sync.
- A modifier still held when a combination hotkey was released could turn the
  injected Ctrl+V into another shortcut (for example Ctrl+Shift+V).
- Holding the hotkey while busy or downloading produced a balloon on every
  auto-repeat.
- A paste failure did not say that the transcript was saved in history.
- The "Ready" balloon appeared before the speech engine was installed.
- User-facing text showed internal key names ("RControlKey"). The default Right
  Ctrl (or any bare modifier) could not be captured again in Settings. The
  Settings title was clipped and the window lacked the app icon.
- The status label did not announce changes to screen readers. The Clear
  history dialog understated what logs retain.
- Menu-action exceptions reached the default WinForms crash dialog.
- A hook failure at startup could leave a ghost tray icon.
- Transcriber cleanup could mask the original error; a capture-thread write
  could race with recording disposal; the runtime zip used a fixed shared temp
  name.
- Dead code: unused, mis-sized `SendInput` declarations; no-op `finally`
  blocks; dead branches in `TranscriptFilter`.
- Flaky ordering in the transcriber cancellation test. New tests cover settings
  load/save, hotkey parsing and display, and transcript filtering.
- Stale docs: history and statistics status, tray actions, the plan baseline,
  `make install` wording, and the test launcher banner.
