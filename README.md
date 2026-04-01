# MurmurKey

MurmurKey is a Windows system tray dictation assistant that records while a push-to-talk shortcut is held, transcribes the clip with `whisper-cpp`, and pastes the text into the active application.

## What It Does

- Runs as a tray app with no main window.
- Uses a configurable global push-to-talk shortcut, defaulting to `Right Control`.
- Waits 100 ms before recording so a quick accidental tap is ignored.
- Records the default microphone while the shortcut is held.
- Plays a short low-volume cue when recording actually starts.
- Invokes `whisper-cpp` after release.
- Defaults to the `small` Whisper model and downloads it automatically when missing.
- Suppresses marker-only transcripts such as `[silence]`, `[laughs]`, or `(bang)` so they are never pasted.
- Places the transcript on the clipboard and sends `Ctrl+V`.
- Writes detailed rolling log files under `%LocalAppData%\WindowsPtt\Logs`.

## Prerequisites

1. Install the .NET 8 SDK on Windows.
2. Make sure the machine can reach `github.com` for the bundled `whisper.cpp` runtime download.
3. Make sure the machine can reach `huggingface.co` if you want automatic model downloads.

## Build And Run

```powershell
dotnet restore
dotnet run
```

From WSL with the Windows SDK:

```bash
make build
make publish
make install
```

`make build` and `make publish` both produce the single-file Windows executable.

Single-file Windows publish:

```powershell
dotnet publish -c Release
```

That produces a single self-contained executable at:

```text
dist\MurmurKey.exe
```

`make install` copies that executable to:

```text
%LocalAppData%\MurmurKey\App\MurmurKey.exe
```

## Configuration

Settings are stored at:

```text
%LocalAppData%\MurmurKey\settings.json
```

Default settings:

```json
{
  "WhisperExecutablePath": "%LocalAppData%\\MurmurKey\\Runtime\\whisper.cpp\\v1.8.4\\Release\\whisper-cli.exe",
  "SelectedModel": "small",
  "WhisperModelPath": "%LocalAppData%\\MurmurKey\\Models\\ggml-small.bin",
  "AutoDownloadModel": true,
  "WhisperArgumentsTemplate": "-m \"{model}\" -f \"{input}\" -otxt -of \"{output_base}\" -t {threads} -np",
  "ThreadCount": 6,
  "Hotkey": "RControlKey",
  "SampleRate": 16000,
  "Channels": 1
}
```

Template placeholders:

- `{model}`: path to the Whisper model
- `{input}`: temporary WAV file recorded from the microphone
- `{threads}`: number of CPU threads passed to `whisper.cpp`
- `{output_base}`: output file prefix used by `-of`

The app downloads the official `whisper.cpp` Windows runtime from the GitHub release ZIP into `%LocalAppData%\MurmurKey\Runtime\whisper.cpp\...` and downloads selected models from `https://huggingface.co/ggerganov/whisper.cpp/resolve/main/` into `%LocalAppData%\MurmurKey\Models` by default. The default arguments assume a `whisper-cpp` CLI that supports `-otxt` and `-of`, which is common in current builds. If your local binary uses different flags, update `WhisperArgumentsTemplate` in the tray app settings or the JSON file.

## Tray Menu

- `Settings...`: edits the paths, audio format, CLI template, and hotkey
- `Open Config File`: opens the JSON file directly in Notepad
- `Open Logs Folder`: opens the diagnostic log directory
- `Exit`: closes the tray app

## Notes

- The app records from the default Windows input device via `NAudio`.
- Recording only starts if the hotkey is still held after 100 ms.
- The app plays a short cue sound when recording starts instead of showing a listening pop-up.
- The app only shows balloon notifications for startup-style status, asset downloads, and errors.
- Pasting is implemented with simulated `Ctrl+V`, so the focused application must accept normal paste shortcuts.
- The app does not restore the previous clipboard contents after paste.
- The app processes one recording at a time. If a transcription is still running, additional recordings are ignored until it finishes.
- Daily log files are written to `%LocalAppData%\MurmurKey\Logs\windows-ptt-YYYYMMDD.log`.
- Release publishes are configured as single-file `win-x64` self-contained builds.
