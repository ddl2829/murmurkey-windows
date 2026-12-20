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
                       TranscriptComposer: filter + dictionary + SpokenCommands + screenshot paths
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

Live preview: while recording, `DictationSession` re-transcribes the audio since the last committed pause back to back and shows it in the overlay. A chunk commits after 4 s at a pause, or at 12 s. The pasted text always comes from a final pass over the whole recording.

Wake phrase (opt-in): while idle and with the model ready, `WakeWordListener` keeps a 16 kHz capture open and cuts it into utterances with a level detector (adaptive noise floor, 300 ms pre-roll, ends after 500 ms of quiet or at 5 s). Speech longer than 5 s is cut into pieces that each repeat the last 1.5 s of the one before, so a phrase spoken across a cut is still heard whole. Each utterance goes to the warm `whisper-server` without vocabulary hints; one is checked at a time, and while it runs the newest arrival waits (an older waiting one is dropped). `WakePhrase` matches the configured phrase word by word, allowing about one letter in four to differ (one in three when the word starts with the same three letters), or as one run of letters when Whisper split or merged a word. When it finds the start phrase, the tray app stops the listener and starts a hands-free `DictationSession` seeded with any words said after the phrase. That session always runs the background preview passes, even with the overlay preview off, and stops itself when a pass contains the stop phrase; the final transcript is cut at the stop phrase. The listener restarts once the clip has been handled. If the microphone cannot be opened, or capture stops on its own (for example, the microphone is unplugged), MurmurKey shows one notice and quietly tries to reopen it every 5 s until it works or the wake phrase is turned off. The listener stays off while a runtime or model download is running. If the stop phrase is already in the same utterance as the start phrase, the dictation finishes at once.

Text shaping, in order: `TranscriptFilter` removes square-bracket markers such as `[BLANK_AUDIO]`, lines that are only a parenthesized label such as `(music)`, and pause ellipses, then flattens the lines into one; the dictionary applies corrections, and, if enabled, `SpokenCommands` acts on "new line", "new paragraph", and "scratch that" within each segment (so a command never reaches back past a screenshot). Every request to Whisper carries a prompt from `VocabularyPrompt`: the user's names and terms plus each dictionary replacement, capped at 600 characters.

Recognition: `WhisperTranscriber` sends each clip to a resident `whisper-server` (`WhisperServer`) on a free loopback port, so the model loads once. Every request uses the same `audio_ctx` of 768 encoder frames (about 15 s of Whisper's 1500-frame, 30 s window). It must never vary: in whisper.cpp 1.8.4 (the release where this was found; MurmurKey now installs 1.9.6), a request whose `audio_ctx` differs from the previous one corrupts later results (changed words, a repeated sentence, a stray "[Music]"), which surfaced as a doubled sentence after live-preview passes. Clips longer than 13.4 s (the window less a 2 s margin) are cut by `AudioSplitter` at the quietest 100 ms in the last 40% of each allowed span, and the pieces are transcribed in order and joined. The server is restarted when its executable, model, or thread count changes, and it is assigned to a kill-on-close job object so it cannot outlive MurmurKey. If the server is missing, fails to start, or a request fails, the clip is transcribed with `whisper-cli` and the user's argument template. A server that failed to start is not retried until those settings change. A piece the server has not answered within 2 minutes is treated the same way: the server is stopped, so the next clip restarts it, and the clip goes to `whisper-cli`.

Install and restart: the `InstallAndRestartAfterPublish` MSBuild target runs `scripts/install-and-restart.ps1` after every Release publish. The app listens on the named auto-reset event `Local\MurmurKey.Exit` and exits gracefully when it is signaled. The script signals until no copy remains, stops any copy still running after the timeout, then copies and starts the new build.

Lifecycle:

- Application-lifetime cancellation is threaded through downloads,
  transcription, delayed activation, insertion, and shutdown.
- Cancelling a `whisper-cli` transcription terminates its process tree; cancelling a server request abandons the HTTP call and leaves the resident server running.
- Partial model/runtime/transcript/audio artifacts have cleanup paths.
- A failed serialized operation releases its gate for later dictation.

The Windows Forms dashboard presents local history, search, copy, status, and estimated typing time saved. Closing it leaves the tray application running. History writes replace the JSON file through a temporary file; dashboard totals cover retained records only. Time saved per dictation is the typing time at 80 wpm minus recording and processing time, floored at zero. The dashboard and Settings share the colors and control styling in `UI/Theme.cs`, which takes its brand from the app icon: a navy keycap with cyan voice bars on a silver bezel. Buttons, stat cards, and the selected Settings tab are drawn as keycaps with a darker lip. The status band and the overlay are brand navy and carry the voice-bar glyph. On Windows 11 both windows' title bars are navy too (DWM caption color). Settings has General and Advanced tabs, each in two columns; the window sizes itself to the taller tab, so nothing scrolls and switching tabs (or Ctrl+Tab) never resizes it.

## Shared runtime and models

ClaudeDive, another local app, keeps the same whisper.cpp release and Whisper models under `%LocalAppData%\ClaudeDive`. Before downloading either, `SharedWhisperCache` hard-links ClaudeDive's copy of the same release or model into MurmurKey's folder, so the files are stored once and each app keeps working if the other is removed.

## Data and capture boundaries

History records store transcript text, creation time, elapsed seconds, and paste status. MurmurKey does not collect application identity, surrounding text, or accessibility content. The one screenshot it takes is explicit: a hands-free Right Alt press saves the focused window to the Screenshots folder so its path can be dictated, and the image is never fed to recognition. Temporary audio is never promoted into history.

## Tests

`tests/WindowsPtt.Tests` covers parsing and display of hotkeys, transcript filtering and composition, dictionary and vocabulary prompts, spoken commands, wake-phrase matching, audio splitting, microphone selection, settings load and save, history, runtime-path migration, and cancellation of downloads, transcription, and application shutdown. Recording, pasting, and the UI are checked by hand.