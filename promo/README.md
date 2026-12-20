# Promo video

`MurmurKey.Promo` renders two promo cuts, both 1920x1080 at 30 fps, each with a voiceover and
music:
- a 30-second cut, `promo/out/murmurkey-promo.mp4`;
- a 60-second cut, `promo/out/murmurkey-promo-60.mp4`.

Review stills go in the same folder, which is ignored by git. The 60-second cut was planned and
council-reviewed in [plan-60s.md](plan-60s.md).

```powershell
dotnet run --project promo -- --ffmpeg D:\ffmpeg\bin\ffmpeg.exe                  # 30 s: stills and video
dotnet run --project promo -- --sixty --ffmpeg D:\ffmpeg\bin\ffmpeg.exe          # 60 s: stills and video
dotnet run --project promo -- [--sixty] --stills                                  # stills only, for quick review
dotnet run --project promo -- [--sixty] --at 25.9,26.0                            # stills at chosen times
dotnet run --project promo -- [--sixty] --ffmpeg D:\ffmpeg\bin\ffmpeg.exe --soundtrack  # promo/out/soundtrack[-60].wav only
```

- `--ffmpeg` defaults to `ffmpeg` on `PATH`.
- Encoding uses libx264 (CRF 18) and AAC at 192 kb/s, at below-normal priority.
- The 30-second cut takes several minutes to encode; the 60-second cut takes about 15.

## What is real and what is drawn

- **Real app windows:** the dashboard and Settings frames are `DashboardForm` and
  `SettingsForm`, shown offscreen and captured with `DrawToBitmap`.
  - The dashboard reads a seeded sample history written to
    `promo/out/sample-data/history.json`; the user's own MurmurKey data is never touched.
  - The 60-second cut adds a dashboard capture with a search applied. It also uses its own
    Settings fixture with generic names only (`pre a → Priya`, `shiv on → Siobhan`).
  - The highlight rings are placed from the controls' real bounds.
  - Sample names and paths are generic (`Alex`, `Priya`, `Sam`).
- **Drawn to match the app:**
  - the desktop, the editors, the 60-second cut's chat, code, notes and coding-agent windows;
  - the keycap;
  - the dictation overlay.

  The overlay is drawn with the same layout, fonts, and colors as `TranscriptionOverlay` at
  150% scale. The real overlay is not used, because showing it puts a topmost window on the
  screen.
- **Key art:** generated with GPT image generation (Luna). If a file is missing, a plain slate
  gradient is used.
  - `docs/concepts/promo-key-art-hero.png`: the title.
  - `promo-key-art-end.png`: the end card.
  - `promo60-key-art-hook.png`: the 60-second cut's opening.
  - `promo60-key-art-private.png`: the 60-second cut's privacy scene.

## Audio

The files in `promo/audio` are generated, and the renders need them.

- **Voiceovers:** ElevenLabs text to speech, Eleven v4, voice "Roos - Kind, Articulate and
  Confident".
  - `voiceover-take1.mp3` is the 30-second cut.
  - `voiceover60-take1.mp3` is the 60-second cut. Its exact input text, tags, and settings are in
    [plan-60s.md](plan-60s.md).
- **Music beds:** both are instrumentals from Google Flow Music.
  - `music-tech-horizon.mp3`: "Tech Horizon", 30 s.
  - `music60-murmurkey.mp3`: "MurmurKey", 58 s.

`Soundtrack.cs` holds one line table per cut:
- It cuts the voiceover into lines at its pauses and starts each line 0.2 s after its scene.
- It ducks the music under the voice with a sidechain compressor.
- It normalizes the mix to about -16 LUFS, with true peaks at -1.5 dBFS.
- The 60-second bed starts 1 s in, so its final chord (from 55.2 s in the track) falls under the
  end card. Its abrupt end at 57.6 s is faded.

If you replace a voiceover:
1. Find the new pauses with ffmpeg's `silencedetect`, and the cue-word times with Whisper's word
   timings.
2. Update the `Lines` table.
3. Update the scene starts and beat times in `PromoVideo.cs` or `PromoVideo.Sixty.cs`.

The beats inside each scene follow the narration. For example, Right Ctrl is released on "Let
go", and the screenshot fires on "Right Alt".

## 30-second timeline

| Time | Scene | Voiceover |
| --- | --- | --- |
| 0–4.4 s | Title on the hero art | "Meet MurmurKey…" |
| 4.4–11.5 s | Hold Right Ctrl: live preview in the overlay, then the text is pasted | "Hold Right Control and talk…" |
| 11.5–17.1 s | Hands-free with a Right Alt screenshot whose path lands in the text | "Double-press for hands-free…" |
| 17.1–20.5 s | Wake phrase | "Or just say: start transcription." |
| 20.5–23.5 s | Dashboard with sample history; the new dictation arrives | "Every dictation, saved and searchable." |
| 23.5–25.6 s | Settings, Dictionary section highlighted | "Teach it your words." |
| 25.6–30 s | End card | "MurmurKey. Private dictation that stays on your PC." |

## 60-second timeline

Scenes are timed to the measured take, with each scene sized by the re-timing rule in
[plan-60s.md](plan-60s.md). The take came in at about 43 s of speech, well under the 50.3 s
ceiling. The spare time is spread across the scenes instead of all going to the end card.

| Time | Scene | Voiceover |
| --- | --- | --- |
| 0–3.6 s | Hook art; the text lines glow on "faster" | "Your thoughts move faster than your fingers." |
| 3.6–8.8 s | Title | "MurmurKey turns speech into text, anywhere on Windows." |
| 8.8–17.1 s | Hold Right Ctrl: live preview, then paste | "Hold Right Control and talk…" |
| 17.1–23.6 s | Chat, code, and notes windows each get a paste; Ctrl+V keycap | "Chat. Code. Notes. If it takes Control V, it takes your voice." |
| 23.6–31.3 s | Hands-free in a coding-agent prompt; Right Alt adds a screenshot path | "Double-press for hands-free. Right Alt adds a screenshot's file path…" |
| 31.3–38.0 s | Wake phrase; the overlay opens just after the phrase | "Hands busy? Turn on the wake phrase, then just say: start transcription." |
| 38.0–43.9 s | Settings: the "pre a → Priya" rule, then Names and terms; overlay inset | "Teach it your words. Fix what it mishears, and add the names you use." |
| 43.9–48.2 s | Dashboard: new dictation and time saved, then a search | "Your recent dictations, saved and searchable." |
| 48.2–54.8 s | Privacy art with three chips | "Recognition runs on your PC. No account. Your voice stays on your machine." |
| 54.8–60 s | End card | "MurmurKey. Say it, and it's typed." |
