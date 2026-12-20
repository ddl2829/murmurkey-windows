# Privacy and Security

This page describes the current implementation. Product requirements and security goals are not guarantees that a capability has shipped.

## Current data handling

- **Recognition and downloads:** Whisper transcription runs on the local PC. The resident whisper-server listens on loopback while MurmurKey is running; when it is disabled or unavailable, MurmurKey uses whisper-cli. A missing runtime is downloaded from GitHub. A missing model is downloaded from Hugging Face when automatic model download is on (the default). If ClaudeDive already has the same files, they are hard-linked instead of downloaded.
- **Microphone audio:** Audio is captured in memory and written to temporary WAV files for transcription. MurmurKey deletes these during normal completion and cleanup; a process or system crash can leave temporary files behind. Audio is not retained as dictation history.
- **Wake phrase:** This is off by default. When enabled, the microphone stays open while MurmurKey is idle. Speech bursts are transcribed locally to check for the phrase. Their temporary audio is deleted, and the text is not logged; diagnostic logs record only duration, word count, result, and timing.
- **History:** Up to 500 accepted dictations are stored in plain-text history.json under %LocalAppData%\MurmurKey. Records contain transcript text, timestamp, elapsed time, and paste status. There is no automatic expiration. Clear history removes these records but not logs or screenshots.
- **Logs:** Plain-text daily logs are retained indefinitely unless the user deletes them. Logs can contain raw and filtered transcripts, paths, settings and model details, and exception information.
- **Screenshots:** Pressing Right Alt during hands-free dictation saves the focused window to a PNG under %LocalAppData%\MurmurKey\Screenshots. The image is not used for recognition. MurmurKey inserts its path into the transcript; the image is not automatically deleted.
- **Settings:** Plain-text JSON in %LocalAppData%\MurmurKey\settings.json includes paths, shortcut, microphone, model choices, dictionary corrections, and vocabulary hints.
- **Clipboard:** Pasting replaces the current clipboard and sends Ctrl+V followed by a space. MurmurKey does not restore the previous clipboard. The paste data asks Windows not to include it in clipboard history or cloud clipboard sync. The dashboard’s manual copy action does not set those formats.

There is no account, cloud transcription, or telemetry in the current implementation. Network access is used to download missing recognition assets.

## Storage locations

| Data | Location |
| --- | --- |
| Settings | %LocalAppData%\MurmurKey\settings.json |
| Transcript history | %LocalAppData%\MurmurKey\history.json |
| Diagnostic logs | %LocalAppData%\MurmurKey\Logs |
| Whisper models | %LocalAppData%\MurmurKey\Models |
| Whisper runtime | %LocalAppData%\MurmurKey\Runtime\whisper.cpp |
| Hands-free screenshots | %LocalAppData%\MurmurKey\Screenshots |
| Temporary audio | Windows temporary directory |

## Security considerations

- The local whisper-server has no authentication. Other programs running on the same PC may be able to send it audio while MurmurKey is running.
- The downloaded runtime and models are fetched over HTTPS, but the current downloaders do not verify pinned cryptographic hashes or signatures.
- Clipboard insertion targets the window that is focused when the paste happens. A completed paste operation does not prove that the target accepted or displayed the text.
- History, logs, settings, and screenshots are not encrypted by MurmurKey. Their confidentiality depends on access to the Windows user profile.

Before distributing binaries, review artifact integrity checks, transcript logging and retention, and the local server’s access boundary.
