# Capabilities and Known Limitations

This page lists what the current build does and where it falls short. [architecture.md](architecture.md) explains how each part works.

## Capture and activation

- **Push-to-talk:** a configurable key or modified key gesture (default Right Ctrl). Recording starts after a 100 ms hold; presses under 0.3 s are discarded as taps.
- **Hands-free:** a double-press starts recording and the next press ends it. Recordings stop after 30 minutes. There is no cancel gesture.
- **Screenshots:** in hands-free mode, Right Alt saves the focused window and inserts the image path at that point in the transcript.
- **Wake phrase (opt-in):** configurable start and stop phrases (default "start transcription" and "stop transcription"), recognized locally by Whisper with tolerant matching. False-positive rates have not been measured.
- **Microphone:** Settings lists recording devices and remembers the choice by name. An unplugged choice falls back to the Windows default with a notice. If the device fails mid-recording, the audio captured so far is still transcribed. There is no input-level test.
- **Audio format:** sample rate and channels are configurable on the Advanced tab without validation.

## Recognition

- **Engine:** a managed whisper.cpp runtime with selectable Whisper models. The model stays loaded in a loopback `whisper-server`, with `whisper-cli` as the fallback.
- **Downloads:** a missing runtime or model is downloaded on first use. There is no progress display, size warning, or checksum verification.
- **Live preview:** the overlay shows a provisional transcript that updates continuously while recording. The pasted text always comes from a final pass.
- **Vocabulary:** dictionary corrections (heard → written, whole word, case-insensitive, single pass) and a list of names and terms. Names, terms, and every correction's replacement are sent to Whisper as a recognition hint.
- **Language:** multilingual models can be selected, but there is no language setting, so whisper.cpp's default language (English) applies. The `whisper-cli` argument template can add `-l`; the server path cannot.

## Text shaping

- Whisper's square-bracket markers such as `[BLANK_AUDIO]` are removed wherever they appear, as are lines that are only a parenthesized label such as `(music)`. Other parentheses are kept. A transcript with nothing else is not pasted.
- Pause ellipses (`...` or `…`) are removed, and transcript lines are flattened into one normalized line, so dictation reads as a continuous stream.
- Optional spoken commands: "new line", "new paragraph", and "scratch that" (which deletes the unfinished sentence, or the previous one when nothing new was said). Off by default because a literal use of the phrase cannot be told apart.

## Delivery and history

- Text is delivered by replacing the clipboard, sending Ctrl+V, and then a space. The paste data is excluded from Windows clipboard history and cloud sync.
- The dashboard keeps the latest 500 transcripts with search, copy, paste status, and clear-all. Rows that were not pasted are marked in amber.
- The dashboard shows word totals and an estimate of typing time saved at 80 words per minute, minus recording and processing time.

## State feedback

- The tray icon carries a corner badge per activity (none when ready, red while listening, blue while preparing or transcribing, orange when attention is needed), and the tooltip names the state, so color is never the only cue.
- The dashboard status band shows the same state with the app icon's voice bars, which move like a level meter while listening unless Windows animation effects are off. The band is a polite live region for screen readers.
- A small no-activate overlay shows the state and, optionally, the live preview. It has no waveform, cancel action, or elapsed time.
- A start cue plays when recording begins; balloons report errors and download waits.

## Known limitations

- **Unverified downloads:** the runtime zip and models are fetched over HTTPS without pinned hashes, and models come from Hugging Face's moving `resolve/main` branch. `whisper-cli.exe` from the zip runs on dictation.
- **Paste target:** text goes to whichever window is focused when transcription finishes, which can be seconds after release. An elevated target silently drops injected input, but history still records it as pasted. The previous clipboard is not restored.
- **No single-instance guard:** two running copies both hook the shortcut, record, and paste.
- **Transcripts in logs:** daily logs contain transcript text and are kept until deleted; clearing history does not clear them.
- **Runtime download opt-out:** "Download the model automatically" applies only to models; a missing runtime is always downloaded.
- **Custom runtime path:** a custom executable path that does not exist triggers a download into the managed folder and then fails on each dictation.
- **Shortcut overlap:** holding Right Ctrl for more than 100 ms as part of an ordinary shortcut (Right Ctrl+C) starts a recording.
- **Leftover temp files:** a crash can leave `windows-ptt-*` WAV files in the Windows temp folder; there is no startup sweep.
- **Shortcut passes through:** the shortcut key is not swallowed, so a non-modifier shortcut such as F8 also reaches the focused app, including its auto-repeat while held. The default Right Ctrl is unaffected.
- **Busy state:** a new dictation is ignored while a download or transcription is running.
- **Display scaling:** forms use fixed pixel layouts and have not been tested on mixed-DPI setups.
- **Release tests:** the app sets a runtime identifier and self-contained output for every Release build, so `dotnet test -c Release` may fail; tests are run in Debug.
