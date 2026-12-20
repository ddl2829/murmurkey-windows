# Architecture

## Current implementation

MurmurKey is a .NET 10 Windows Forms tray application. Release publishing targets a self-contained `win-x64` executable.

~~~text
Global keyboard hook (hold, double-press, Right Alt)
        |
        v
TrayAppContext --> DictationSession --> RecordingSession (NAudio, in memory)
        |               |      |              |
        |               |      +-- screenshot split points (WindowScreenshotService)
        |               |                     |
        |               +-- live preview ---> local whisper-server --> TranscriptionOverlay
        |                                     |
        +--> runtime/model download --> temp WAV --> whisper-server
                                               |
                                               +--> whisper-cli fallback
                                               |
                                               v
                       TranscriptComposer: filter + TranscriptDictionary + screenshot paths
                                               |
                                               v
                                 clipboard + simulated Ctrl+V
~~~

Current durable locations:

- Settings: `%LocalAppData%\MurmurKey\settings.json`
- Logs: `%LocalAppData%\MurmurKey\Logs`
- Transcript history: `%LocalAppData%\MurmurKey\history.json` (latest 500 results)
- Models: `%LocalAppData%\MurmurKey\Models`
- Runtime: `%LocalAppData%\MurmurKey\Runtime`
- Hands-free screenshots: `%LocalAppData%\MurmurKey\Screenshots`
- Installation (each Release publish): `%LocalAppData%\MurmurKey\App`

Dictation input: holding the shortcut records until release; presses under 0.3 s are taps and are discarded. Two taps within 0.4 s start hands-free recording, which the next press ends. In hands-free mode, the hook swallows Right Alt and marks a screenshot at the current audio offset. Capture runs after the hook callback returns, because a slow low-level hook is removed by Windows. When recording ends, each audio segment between screenshots is transcribed separately and the screenshot paths are interleaved with the text. The overlay is a no-activate, click-through, topmost window excluded from screen capture.

Wake phrase (opt-in): while idle and with the model ready, `WakeWordListener` keeps a 16 kHz capture open and cuts it into utterances with a level detector (adaptive noise floor, 300 ms pre-roll, ends after 500 ms of quiet or at 5 s). Speech longer than 5 s is cut into pieces that each repeat the last 1.5 s of the one before, so a phrase spoken across a cut is still heard whole. Each utterance goes to the warm `whisper-server` without vocabulary hints; one is checked at a time, and while it runs the newest arrival waits (an older waiting one is dropped). `WakePhrase` matches the configured phrase word by word, allowing about one letter in four to differ (one in three when the word starts with the same three letters), or as one run of letters when Whisper split or merged a word. When it finds the start phrase, the tray app stops the listener and starts a hands-free `DictationSession` seeded with any words said after the phrase. That session always runs the background preview passes, even with the overlay preview off, and stops itself when a pass contains the stop phrase; the final transcript is cut at the stop phrase. The listener restarts once the clip has been handled.

Text shaping, in order: `TranscriptFilter` drops marker-only lines, the dictionary applies corrections, and, if enabled, `SpokenCommands` acts on "new line", "new paragraph", and "scratch that" within each segment (so a command never reaches back past a screenshot). Every request to Whisper carries a prompt from `VocabularyPrompt`: the user's names and terms plus each dictionary replacement, capped at 600 characters.

Recognition: `WhisperTranscriber` sends each clip to a resident `whisper-server` (`WhisperServer`) on a free loopback port, so the model loads once. Every request uses the same `audio_ctx` of 768 encoder frames (about 15 s of Whisper's 1500-frame, 30 s window). It must never vary: in whisper.cpp 1.8.4 (the release where this was found; MurmurKey now installs 1.9.6), a request whose `audio_ctx` differs from the previous one corrupts later results (changed words, a repeated sentence, a stray "[Music]"), which surfaced as a doubled sentence after live-preview passes. Clips longer than 13.4 s (the window less a 2 s margin) are cut by `AudioSplitter` at the quietest 100 ms in the last 40% of each allowed span, and the pieces are transcribed in order and joined. The server is restarted when its executable, model, or thread count changes, and it is assigned to a kill-on-close job object so it cannot outlive MurmurKey. If the server is missing, fails to start, or a request fails, the clip is transcribed with `whisper-cli` and the user's argument template. A server that failed to start is not retried until those settings change.

Install and restart: the `InstallAndRestartAfterPublish` MSBuild target runs `scripts/install-and-restart.ps1` after every Release publish. The app listens on the named auto-reset event `Local\MurmurKey.Exit` and exits gracefully when it is signaled. The script signals until no copy remains, stops any copy still running after the timeout, then copies and starts the new build.

Current strengths:

- Local recognition with no account or remote service dependency.
- Application-lifetime cancellation is threaded through downloads,
  transcription, delayed activation, insertion, and shutdown.
- Cancelled transcription terminates the process tree.
- Partial model/runtime/transcript/audio artifacts have cleanup paths.
- A failed serialized operation releases its gate for later dictation.

The Windows Forms dashboard presents local history, search, copy, status, and estimated typing time saved. Closing it leaves the tray application running. History writes replace the JSON file through a temporary file; dashboard totals cover retained records only. Time saved per dictation is the typing time at 80 wpm minus recording and processing time, floored at zero. The dashboard and Settings share the colors and control styling in `UI/Theme.cs`, which takes its brand from the app icon: a navy keycap with cyan voice bars on a silver bezel. Buttons, stat cards, and the selected Settings tab are drawn as keycaps with a darker lip. The status band and the overlay are brand navy and carry the voice-bar glyph. On Windows 11 both windows' title bars are navy too (DWM caption color). Settings has General and Advanced tabs, each in two columns; the window sizes itself to the taller tab, so nothing scrolls and switching tabs (or Ctrl+Tab) never resizes it.

## Boundaries to introduce before capability growth

1. **Capture service:** device enumeration, session control, levels, VAD, and
   audio artifact ownership.
2. **Recognition provider:** interchangeable local engines, streaming/batch results,
   language/model capabilities, progress, cancellation, and cost/privacy
   metadata.
3. **Text shaping pipeline:** ordered deterministic transforms, provenance,
   idempotence where applicable, and reversible output.
4. **Target and insertion service:** target capture, focus validation, direct
   insertion adapters, clipboard fallback, verification, and undo.
5. **History/recovery store:** transactional transcript records plus strictly
   temporary audio ownership for active recovery.
6. **Writing command engine:** separate bounded editing, formatting, snippet,
   and dictation-control commands from free dictation.
7. **Settings/migration service:** versioned schema, atomic writes, validation,
   secrets, import/export, and policy.
8. **Update/model manager:** signed metadata, hashes, progress, disk planning,
   rollback, and garbage collection.
9. **Diagnostics:** structured redacted events, support bundle, performance
   measurements, and opt-in telemetry.

These are capability boundaries, not a request to create one-use abstractions.
Introduce each boundary with the first end-to-end workflow that needs it.

## Data model outline

Current history records store transcript text, creation time, elapsed seconds, and paste status. If recovery or richer history is added, define records such as:

- `DictationSession`: identifier, timestamps, state, activation/profile,
  microphone, language, and engine/model; no source-app or text-field context.
- `AudioArtifact`: temporary path, format, duration, checksum, active recovery
  state, and mandatory deletion deadline; never a history record.
- `TranscriptRevision`: raw recognition, deterministic transforms, user
  correction, timestamps, and recognition-engine provenance.
- `InsertionAttempt`: insertion method, result, verification, error, and undo
  state without retained target identity or target content.
- `VocabularyEntry`: spoken form, written form, language, scope, source.
- `Profile`: activation, audio, recognition, formatting, insertion, app match.

Do not collect application identity, selected/surrounding target text,
accessibility content, or screenshots for recognition or shaping. The one
exception to screenshot capture is explicit: a hands-free Right Alt press saves
the focused window to the Screenshots folder so its path can be dictated. It is
never fed to recognition. Target
identity may exist transiently only to deliver text safely and must not be
written to history or logs. Persist transcripts according to the history policy.
Never promote temporary audio into durable history.

## Technical decisions requiring records

- History schema versioning, retention, and migration under the current user's
  LocalAppData.
- Local recognition engine interface and hardware-acceleration strategy.
- UI Automation/direct insertion versus clipboard fallback ordering.
- Streaming recognition architecture and provisional text correction.
- Writing extension or scripting trust model.
- Model manifest source, integrity verification, licensing, and update policy.
- Single-instance and inter-process activation.
- Crash recovery and orphan artifact reconciliation.
- Code signing, installer format, update framework, and rollback.
- Supported Windows versions, architectures, and hardware acceleration.
- Reproducible community build and release-provenance strategy.

## Verification strategy

- Unit tests for parsing, filtering, transforms, state transitions, retention,
  migrations, and security boundaries.
- Contract tests for recognition providers and insertion adapters.
- Process tests for cancellation, descendants, output draining, and cleanup.
- Windows integration tests across common control types and integrity levels.
- Hardware/device tests for microphone changes, sleep/resume, Bluetooth, and
  exclusive-mode conflicts.
- Accessibility automation plus manual screen-reader and high-contrast passes.
- Golden speech datasets segmented by language, accent, noise, domain, and
  correction style.
- Soak and fault-injection tests for repeated dictation, downloads, disk-full,
  network loss, process crashes, and shutdown at each state.
