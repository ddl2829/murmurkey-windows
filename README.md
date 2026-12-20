# MurmurKey

MurmurKey is a Windows tray app for local push-to-talk dictation. Hold a shortcut, speak, and release; whisper.cpp transcribes the recording on your PC and MurmurKey pastes the text into the focused app.

**Local recognition · No account · Searchable dictation history**

## Screenshot

<p align="center">
  <img src="docs/screenshots/dashboard.png" alt="MurmurKey dashboard with recent sample dictations, transcript, word totals, and estimated typing time saved" width="900">
</p>

<p align="center"><em>The Windows app with sample dictations.</em></p>

## What it does

- Hold the configurable shortcut to record. The default is **Right Ctrl**. An overlay can show a live transcript preview.
- Double-press the shortcut for hands-free dictation, then press it once to finish; recordings stop after 30 minutes. While hands-free, **Right Alt** captures the focused window and inserts the screenshot path into the transcript.
- Optionally enable the wake phrase **start transcription** to begin hands-free dictation and **stop transcription** to finish; both phrases can be changed in Settings.
- Add case-insensitive dictionary corrections and names or terms to help recognition.
- Search and copy the latest 500 saved dictations. The dashboard shows retained word totals and estimates typing time saved against an 80-words-per-minute baseline, minus recording and processing time.
- Optionally say “new line”, “new paragraph”, or “scratch that” to edit the current dictation.

The recognizer needs its runtime and model. If missing, MurmurKey downloads them on first use from GitHub and Hugging Face. Wait for the dashboard to show Ready before dictating.

## Requirements

- Windows. The project does not currently specify a minimum Windows version.
- .NET 8 SDK to build and run from source.
- A microphone.
- Internet access for the first runtime and model download, unless both are already installed and configured.

This project targets .NET 8. Microsoft ended support for .NET 8 on November 10, 2026; see the [official .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). Retarget to a supported .NET version before distributing a maintained binary release.

## Build and run

From the repository folder in PowerShell:

~~~powershell
dotnet restore
dotnet run --project WindowsPtt.csproj
~~~

The dashboard opens at launch. You can also run [Start MurmurKey.cmd](<Start MurmurKey.cmd>) from the checkout.

To create a self-contained Windows x64 build without installing or restarting the current app:

~~~powershell
dotnet publish WindowsPtt.csproj -c Release -o dist -p:InstallAfterPublish=false
.\dist\MurmurKey.exe
~~~

Release publishing installs to %LocalAppData%\MurmurKey\App and requests running MurmurKey copies to exit unless InstallAfterPublish=false is set. [Publish MurmurKey.cmd](<Publish MurmurKey.cmd>) intentionally uses that install-and-restart behavior.

## Use it

1. Focus a text field in the app where you want to write.
2. Hold **Right Ctrl** and speak. Release it to transcribe and paste.
3. For hands-free dictation, double-press Right Ctrl, speak, then press it once to finish.

MurmurKey replaces the clipboard contents, sends **Ctrl+V**, and then types a space. The target field must accept the standard paste shortcut. MurmurKey can tell whether its paste operation completed, but not whether the target app accepted the text. If insertion fails, open the dashboard and copy the saved transcript.

Dictionary examples include “cloud code” → “Claude Code”. Remove a correction with its **✕** button or the Delete key. Names and terms are sent as recognition hints, not guaranteed spellings.

## Privacy and local data

Recognition runs locally after the runtime and model are available. There is no account, cloud transcription, or telemetry in the current implementation. First-run downloads use GitHub and Hugging Face.

History and diagnostic logs are plain text under the current Windows user's LocalAppData. History keeps up to 500 dictations without automatic expiration. Logs are retained until deleted and can contain transcript text. Clearing history does not clear logs or saved screenshots. If wake phrase is enabled, the microphone stays open while MurmurKey is idle and nearby speech is transcribed locally to check for the phrase.

See [Privacy and Security](docs/privacy-security.md) for storage locations and details.

## Troubleshooting

- **The app is not ready:** allow the runtime and model downloads to finish. First use needs internet unless the files are already installed.
- **No speech is captured:** choose the intended microphone in Settings and check Windows microphone access.
- **Text does not appear:** focus a text field that accepts Ctrl+V. If the paste is not accepted, copy the saved transcript from the dashboard.
- **A download or transcription fails:** check the MurmurKey Logs folder from the tray menu and confirm that the configured model and runtime paths exist.

## Run tests

~~~powershell
dotnet test tests\WindowsPtt.Tests\WindowsPtt.Tests.csproj
~~~

## Project status

There are currently no GitHub Release downloads. Build from source using the instructions above. No LICENSE file has been added, so the project’s reuse terms are not specified.

See the [documentation index](docs/README.md) for product and engineering notes. The promo renderer and its inputs are documented in [promo/README.md](promo/README.md).
