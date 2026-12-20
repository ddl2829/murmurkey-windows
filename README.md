# MurmurKey

**Less typing. More room to think.**

Turn spoken thoughts into messages, notes, and drafts on Windows. Hold a shortcut, say what you mean, and release. MurmurKey transcribes on your PC with `whisper.cpp`, then sends the text to the focused app with **Ctrl+V**.

**Local recognition | No account | Searchable dictation history**

[**Get started**](#get-started) | [See how it works](#from-thought-to-text) | [Privacy and data](#privacy-and-data)

<p align="center">
  <img src="docs/screenshots/dashboard.png" alt="MurmurKey dashboard with recent dictations beside the full transcript, word totals, and estimated typing time saved" width="900">
</p>

<p align="center"><em>The actual Windows app, shown with sample dictations.</em></p>

## Keep your train of thought

For the reply you'd rather say aloud, the note you want to capture before it slips away, and the draft that starts with talking it through.

| Your next step | How MurmurKey helps |
| --- | --- |
| Speak into a text field | A configurable global shortcut records while held, then starts transcription on release. A small overlay near the bottom of the screen shows what MurmurKey hears as you speak. |
| Talk without holding a key | Double-press the shortcut for hands-free mode, then press it once more to finish. While hands-free, **Right Alt** screenshots the focused window and puts the image's file path into your text at that point. |
| Start without touching the keyboard | Turn on the wake phrase in Settings, then say "start transcription" (or your own phrase) to begin hands-free dictation and "stop transcription" to finish. |
| Fix words it keeps getting wrong | Add dictionary corrections such as "cloud code" → "Claude Code" in Settings, and list names and terms so Whisper spells them your way to begin with. Corrections apply to every transcript before it is pasted. |
| Find something you already said | Search and copy locally saved dictations, up to 500. Wide windows show history beside the full transcript. |
| Get back to your work | Close the dashboard and keep dictating from the tray. A small badge on the tray icon shows what MurmurKey is doing: red while listening, blue while transcribing or preparing, orange when something needs attention, and no badge when ready. Double-click the tray icon to return. |
| See what adds up | View retained word totals and estimated typing time saved, using an 80 wpm baseline minus recording and processing time. |

Recognition runs locally once the engine and model are installed. First-run downloads need internet access. **Local storage is plain text:** history and diagnostic logs can contain your words. [See what is saved and how to clear it.](#privacy-and-data)

## Get started

You'll need **Windows, the .NET 8 SDK, a microphone, and this source checkout**. These commands build and run the app from source.

From Windows PowerShell in the project folder:

```powershell
dotnet restore
dotnet run
```

You can also double-click [Start MurmurKey.cmd](<Start MurmurKey.cmd>) from the checkout.

The dashboard opens on launch. With default settings, MurmurKey downloads the `whisper.cpp` runtime from GitHub and the `small` Whisper model from Hugging Face if they are missing. If [ClaudeDive](../claudedive) already has them, MurmurKey hard-links its copies instead (no second download and no extra disk space; each app keeps working if the other is removed). Wait for the ready status before your first dictation. Setup time and transcription speed depend on your connection, selected model, and hardware.

### From thought to text

1. **Focus a text field** in the app where you want to write.
2. **Hold Right Ctrl and speak.** A short cue tells you recording has started, and the overlay shows a running preview of your words. Taps shorter than 0.3 s are never transcribed.
3. **Release to transcribe.** MurmurKey replaces the clipboard contents and sends **Ctrl+V**, followed by a space. The target app must accept normal paste shortcuts.

**Hands-free:** double-press the shortcut (two taps within 0.4 s) and speak as long as you like, then press the shortcut once to transcribe. Recordings stop automatically after 30 minutes. While hands-free, press **Right Alt** to capture the focused window. The screenshot is saved as a PNG under `%LocalAppData%\MurmurKey\Screenshots`, and its full path is inserted into the pasted text where you pressed the key, for example `Look at this error C:\Users\you\AppData\Local\MurmurKey\Screenshots\screenshot-20261218-214501-123.png and fix it`. MurmurKey swallows that Right Alt press so the focused app does not open its menu bar. The overlay is left out of screenshots. If your shortcut is Right Alt itself, hands-free screenshots are unavailable.

**Wake phrase:** turn on **Wake phrase** in Settings, then say "start transcription" whenever MurmurKey is idle. It plays the listening cue and starts hands-free dictation; anything you say in the same breath after the phrase becomes the start of the text. Say "stop transcription" (or press the shortcut) to finish; the phrase itself is left out of the text. Change either phrase under **Start phrase** and **Stop phrase**: two or three distinct words you would not otherwise say work best. Matching tolerates how Whisper writes what it hears (any capitalization and punctuation, a word split or merged, a near-miss such as "start transcribing"), but not a different word, so "restart" does not count as "start". To hear the phrase, MurmurKey keeps the microphone open while idle (Windows shows the microphone-in-use icon) and transcribes each burst of speech it picks up, so the CPU works whenever someone nearby talks. Pause briefly after the phrase so it is checked before you continue.

**Names and terms:** list names, product names, and jargon under **Names and terms**, separated by commas. MurmurKey passes them to Whisper as a hint with every clip, together with each dictionary **Replace with** value, so Whisper tends to spell them that way in the first place. It is a hint, not a guarantee; use a dictionary correction for anything it still gets wrong.

**Spoken commands** (Advanced tab, off by default): say "new line" or "new paragraph" to break the text, or "scratch that" to delete what you just said: the unfinished sentence, or the previous sentence if you had just finished one. Leave it off if you need to dictate those phrases literally.

**Fast results:** MurmurKey keeps the speech model loaded in a background `whisper-server` process (part of the downloaded engine) that listens only on `127.0.0.1`. Clips skip the model load, and the server reads about 15 seconds of audio per request instead of Whisper's usual 30, so an 8-second clip with the `small` model takes about 1.2 seconds instead of about 3. Longer clips are cut at pauses into pieces of up to about 13 seconds, transcribed one after another. The server uses memory for as long as MurmurKey runs, roughly the model's size (about 650 MB for `small`). It restarts when you change the model, engine, or thread count, and it closes with MurmurKey, even if MurmurKey crashes. Turn off **Keep the model loaded** under the speech model setting to free that memory; each clip then runs `whisper-cli` and loads the model again. If the server cannot start, MurmurKey also falls back to `whisper-cli`.

Use Settings to change the shortcut, microphone, speech model, live preview, or dictionary. The microphone list shows the recording devices Windows offers; choose **Windows default microphone** to follow the Windows setting. MurmurKey remembers the device by name, so it stays selected when other devices are added or removed. If it is unplugged, MurmurKey records with the Windows default and says so. Use **Refresh** after plugging in a new device while Settings is open. The live preview updates continuously while you speak, re-transcribing your recent words as fast as the engine keeps up (several times a second with the model kept loaded), so it keeps the CPU busy while you record; turn it off to keep only the status overlay. To add a dictionary correction, type what Whisper writes and what it should say instead, then press **Add** or Enter. Corrections match whole words in any capitalization, and an empty **Replace with** removes the word, for example `um`. Click a correction to load it back into the fields and change it; remove it with its **✕** or the Delete key. A correction still in the fields when you press Save is added too. MurmurKey processes one clip at a time; wait for it to finish before dictating again. If a result was saved to history, you can reopen the dashboard and copy it, including after a failed paste attempt. Paste status reports whether the operation completed; it cannot confirm what appeared in the target app.

## Make it yours

Your shortcut and speech model are front and center. The **Advanced** tab holds engine paths, command-line arguments, CPU threads, and audio options.

<p align="center">
  <img src="docs/screenshots/settings.png" alt="MurmurKey settings, General tab: push to talk and recognition on the left, the dictionary corrections list on the right" width="760">
</p>

<p align="center"><em>Everyday controls first. Technical options when you need them.</em></p>

## Build, install, and restart

```powershell
dotnet publish -c Release -o dist
```

Each Release publish builds the self-contained **win-x64** `dist\MurmurKey.exe`, installs it to `%LocalAppData%\MurmurKey\App\MurmurKey.exe`, and restarts MurmurKey from there ([scripts/install-and-restart.ps1](scripts/install-and-restart.ps1)). Running copies, including one started with `dotnet run`, are asked to exit cleanly first and are stopped only if they have not exited after 20 seconds. Add `-p:InstallAfterPublish=false` to build without installing. The build includes the .NET runtime; the Whisper engine and model are separate downloads on first use when missing. [Publish MurmurKey.cmd](<Publish MurmurKey.cmd>) runs the same publish command.

A 30-second promo video, with a voiceover and music, is rendered from the real dashboard and Settings windows with sample data; see [promo/README.md](promo/README.md).

## Setup and maintenance

<details>
<summary>Configuration and model options</summary>

Settings are saved under the current Windows user's LocalAppData directory:

| Data | Location |
| --- | --- |
| Settings | `%LocalAppData%\MurmurKey\settings.json` |
| Dictation history | `%LocalAppData%\MurmurKey\history.json` |
| Diagnostic logs | `%LocalAppData%\MurmurKey\Logs` |
| Whisper models | `%LocalAppData%\MurmurKey\Models` |
| Whisper runtime | `%LocalAppData%\MurmurKey\Runtime\whisper.cpp\v1.8.4` |
| Hands-free screenshots | `%LocalAppData%\MurmurKey\Screenshots` |
| Installed app (each Release publish) | `%LocalAppData%\MurmurKey\App\MurmurKey.exe` |

On first launch, MurmurKey creates `settings.json`. Saves are atomic. If the file cannot be read, MurmurKey starts with defaults, shows an error, and keeps a copy of the unreadable file as `settings.json.corrupt-<timestamp>`. Paths in that file are expanded absolute Windows paths. The default model is `small`; available models are `tiny.en`, `tiny`, `base.en`, `base`, `small.en`, `small`, `medium.en`, `medium`, `large-v3`, and `large-v3-turbo`.

The Settings window puts your shortcut and speech model first. Open the **Advanced** tab to edit runtime and model paths, audio format, thread count, and `whisper.cpp` command-line arguments. The command-line arguments apply only to `whisper-cli`, which runs when **Keep the model loaded** is off or the background server is unavailable. The server is started with the model path and thread count. The default arguments are:

```text
-m "{model}" -f "{input}" -otxt -of "{output_base}" -t {threads} -np
```

Template placeholders:

- `{model}`: path to the Whisper model
- `{input}`: temporary WAV recording
- `{threads}`: CPU threads passed to `whisper.cpp`
- `{output_base}`: output file prefix used by `-of`

The thread-count default is the logical processor count minus two, clamped to 2-16. If your `whisper.cpp` build uses different command-line flags, update the arguments in Settings or `settings.json`.

</details>

<details>
<summary>Build and install from WSL</summary>

The included Makefile uses the **Windows** .NET SDK from WSL:

```bash
make build
# or: make publish
make install
```

`make build`, `make publish`, and `make install` all restore and publish `dist/MurmurKey.exe`, which installs it to `%LocalAppData%\MurmurKey\App\MurmurKey.exe` and restarts the app.

Requirements:

- Windows .NET is installed at `/mnt/c/Program Files/dotnet/dotnet.exe`.
- `powershell.exe` and `wslpath` are available in WSL.
- The checkout is on a Windows-mounted drive, such as `/mnt/c/Users/<you>/source/murmurkey-windows`.

Do not use this Makefile from a checkout in the WSL Linux filesystem, such as `~/source/murmurkey-windows`. The Windows SDK sees that checkout through a `\\wsl.localhost\...` UNC path, which this Makefile cannot use for its publish output. Move or clone the checkout under `/mnt/c/...`, or use the Linux .NET SDK with a Windows target instead.

</details>

<details>
<summary>Logs</summary>

MurmurKey appends to a daily file named for the current Windows local date:

```text
%LocalAppData%\MurmurKey\Logs\windows-ptt-YYYYMMDD.log
```

The next write after midnight goes to the new date's file; the app does not need to restart. Daily naming is not log rotation: files are not rotated by size and are not automatically deleted. Logs are plain text and can contain transcript text, paths, settings and model details, and exception information.

</details>

<a id="privacy-and-data"></a>

<details>
<summary>Privacy and data</summary>

- **Local processing:** Audio is passed to a local `whisper-server` process over the loopback interface (`127.0.0.1`), or to `whisper-cli`, after the runtime and model are available. The loopback server has no authentication, so other programs running on this PC could send it audio to transcribe while MurmurKey runs. MurmurKey has no account, cloud transcription, or telemetry in the current implementation. Runtime and model downloads come from GitHub and Hugging Face.
- **Wake phrase:** Off by default. When on, the microphone stays open while MurmurKey is idle, and each burst of speech it hears is written to a short-lived temp WAV, transcribed locally to check for the start phrase, and deleted. What it hears is not saved or logged; each check logs only its length, word count, and whether the phrase was heard.
- **Temporary audio:** Microphone input is held in memory while you record. Short-lived WAV files are written to the temp folder for each transcription request, including live-preview passes, and deleted afterward. MurmurKey does not retain audio as dictation history.
- **Screenshots:** Only when you press Right Alt in hands-free mode, MurmurKey saves the focused window's visible pixels as a PNG in `%LocalAppData%\MurmurKey\Screenshots`. Screenshots are never used for recognition, are not deleted automatically, and are not removed by Clear history; delete the folder's files yourself when you no longer need them. Their paths also appear in history and logs.
- **Dictionary:** Rules are saved in `settings.json`.
- **Transcript history:** After a successful history file write, up to 500 accepted dictations are stored unencrypted in `history.json`, including text, timestamp, elapsed recording and processing time, and paste status. History does not recover work interrupted before saving. There is no automatic expiration. Clear history removes these records and resets dashboard totals after confirmation; it does not delete diagnostic logs.
- **Diagnostic logs:** Plain-text daily logs are retained indefinitely unless you delete them. They may contain raw and filtered transcripts, paths, settings and model metadata, and exception details.
- **Clipboard and paste:** MurmurKey replaces the current clipboard contents and does not restore them. The transcript is marked so Windows excludes it from clipboard history (Win+V) and cloud clipboard sync. If paste fails, the transcript is still saved in history. Paste uses simulated `Ctrl+V`; a successful paste status means the operation returned successfully, not that the focused app accepted or displayed the text.
- **Time-saved estimate:** The dashboard estimates `max(0, words / 80 * 60 - elapsed seconds)` for each result. Totals cover retained history, not lifetime use.

</details>
<details>
<summary>Run tests</summary>

Run the Windows-targeted tests from Windows or WSL with the Windows .NET SDK:

```powershell
dotnet test tests\WindowsPtt.Tests\WindowsPtt.Tests.csproj
```

</details>
