# Promo video

`MurmurKey.Promo` renders a 30-second, 1920x1080, 30 fps promo video with a voiceover and
music to `promo/out/murmurkey-promo.mp4` (ignored by git), plus review stills in the same folder.

```powershell
dotnet run --project promo -- --ffmpeg D:\ffmpeg\bin\ffmpeg.exe                # stills and video
dotnet run --project promo -- --stills                                          # stills only, for quick review
dotnet run --project promo -- --ffmpeg D:\ffmpeg\bin\ffmpeg.exe --soundtrack    # promo/out/soundtrack.wav only
```

`--ffmpeg` defaults to `ffmpeg` on `PATH`. Encoding uses libx264 (CRF 18) and AAC at 192 kb/s,
at below-normal priority, and takes several minutes.

## What is real and what is drawn

- **Real app windows:** the dashboard and Settings frames are `DashboardForm` and
  `SettingsForm`, shown offscreen and captured with `DrawToBitmap`. The dashboard reads a
  seeded sample history written to `promo/out/sample-data/history.json`; the user's own
  MurmurKey data is never touched. Sample names and paths are generic (`Alex`, `Priya`).
- **Drawn to match the app:** the desktop, the text editor, the keycap, and the dictation
  overlay. The overlay is drawn with the same layout, fonts, and colors as
  `TranscriptionOverlay` at 150% scale; the real overlay is not used because showing it
  puts a topmost window on the screen.
- **Key art:** `docs/concepts/promo-key-art-hero.png` and `promo-key-art-end.png`, generated
  with GPT image generation (Luna). If they are missing, a plain slate gradient is used.

## Audio

Both files in `promo/audio` are generated, and the render needs them:

- `voiceover-take1.mp3`: ElevenLabs text to speech, voice "Roos - Kind, Articulate and
  Confident". Script:
  > Meet MurmurKey. Hold a key, say it... it's typed. Hold Right Control and talk. Your words
  > appear as you speak. Let go, and it lands right where you were typing. Double-press for
  > hands-free. Right Alt drops in a screenshot. Or just say: "start transcription." Every
  > dictation, saved and searchable. Teach it your words. MurmurKey. Private dictation that
  > stays on your PC.
- `music-tech-horizon.mp3`: "Tech Horizon", a 30-second instrumental bed from Google Flow Music.

`Soundtrack.cs` cuts the voiceover into its seven lines at the pauses and starts each one about
0.2 s after its scene. It ducks the music under the voice with a sidechain compressor and
normalizes the mix to about -16 LUFS, with true peaks at -1.5 dBFS. If you replace the
voiceover, find the new pauses (for example with ffmpeg's `silencedetect`) and update the
`Lines` table there. The scene starts in `PromoVideo.cs` and the key timings inside each scene
follow the narration. For example, Right Ctrl is released on "Let go", and the screenshot
fires on "Right Alt".

## Timeline

| Time | Scene | Voiceover |
| --- | --- | --- |
| 0–4.4 s | Title on the hero art | "Meet MurmurKey…" |
| 4.4–11.5 s | Hold Right Ctrl: live preview in the overlay, then the text is pasted | "Hold Right Control and talk…" |
| 11.5–17.1 s | Hands-free with a Right Alt screenshot whose path lands in the text | "Double-press for hands-free…" |
| 17.1–20.5 s | Wake phrase | "Or just say: start transcription." |
| 20.5–23.5 s | Dashboard with sample history; the new dictation arrives | "Every dictation, saved and searchable." |
| 23.5–25.6 s | Settings, Dictionary section highlighted | "Teach it your words." |
| 25.6–30 s | End card | "MurmurKey. Private dictation that stays on your PC." |
