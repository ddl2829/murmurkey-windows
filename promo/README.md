# Promo video

`MurmurKey.Promo` renders a 30-second, 1920x1080, 30 fps promo video to
`promo/out/murmurkey-promo.mp4` (ignored by git), plus review stills in the same folder.

```powershell
dotnet run --project promo -- --ffmpeg D:\ffmpeg\bin\ffmpeg.exe   # stills and video
dotnet run --project promo -- --stills                             # stills only, for quick review
```

`--ffmpeg` defaults to `ffmpeg` on `PATH`. Encoding uses libx264 (CRF 18) at below-normal
priority and takes several minutes.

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

## Timeline

| Time | Scene |
| --- | --- |
| 0–4 s | Title on the hero art |
| 4–12 s | Hold Right Ctrl: live preview in the overlay, then the text is pasted |
| 12–18 s | Hands-free with a Right Alt screenshot whose path lands in the text |
| 18–21.5 s | Wake phrase |
| 21.5–25 s | Dashboard with sample history; the new dictation arrives |
| 25–27.5 s | Settings, Dictionary section highlighted |
| 27.5–30 s | End card |

The video has no audio track.
