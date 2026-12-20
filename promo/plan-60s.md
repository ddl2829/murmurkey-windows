# 60-second promo plan

Status: generated and cut. See "Generation results" at the end and [README.md](README.md) for the
final timeline.

## Goal and audience

- **Goal:** a 60-second promo that makes a Windows user want to try MurmurKey, using the real app
  windows and drawn animations in the style of the existing 30-second cut (`promo/README.md`).
- **Audience:** people who write all day on Windows: messages, docs, notes, and prompts for coding
  agents. They would rather say it than type it.
- **One message:** hold a key, say it, and it's typed wherever you are, privately, on your own PC.
- **Supporting points, in order:**
  - live preview, and it pastes anywhere;
  - hands-free, with screenshot paths for coding agents;
  - wake phrase;
  - it learns your words;
  - searchable history;
  - local and private.

## Claims we can make, and ones we can't

Every spoken or on-screen claim must be true of the current app. README.md is the source of truth.

**OK to claim:**
- Recognition runs on your PC (`whisper.cpp`), and audio is not sent anywhere.
- No account.
- Recent history (up to 500 dictations) is saved on your PC and is searchable. Say "recent", not "every".
- It works in any app that accepts Ctrl+V.
- The overlay previews your words as you speak, with dictionary corrections already applied.
- Double-press the shortcut for hands-free.
- While hands-free, Right Alt saves a screenshot and inserts its file path into the finished text.
- The wake phrase can be turned on in Settings, and the phrase is yours to change.
- The dictionary fixes words, and the names-and-terms list steers spelling.
- Time saved is an estimate, against 80 wpm typing.

**Not OK:**
- "free", a download URL, or a price. There's no license or public release yet.
- "works offline" without qualification. The first run downloads the engine and model.
- "instant". A short clip takes about a second with the model loaded.
- Accuracy percentages.
- That an assistant "sees" a screenshot. Only the file path is inserted, so only a tool that can
  open local files, such as a coding agent, can use it.
- That the wake phrase works without setup. It's off by default.

**Names and depictions:**
- Sample names and paths are generic (Alex, Priya, Siobhan, Sam).
- No real person, company, or product name or logo appears, on screen or in the dictionary
  examples. The 60-second cut seeds its own Settings fixture (see Animation build).
- App windows in the montage are generic editors, not imitations of real products.

## Storyboard and timing

Times are in seconds. VO lines start 0.2 s after their scene starts. "Sync" is the on-screen beat
that must land on a word.

**These times are provisional.** Roos's pace varies by line length. In the 30-second take she
spoke about 0.35 s per word on long lines and 0.46 to 0.56 s per word on short ones, so no fixed
rate can size every scene in advance. The table uses those measured rates. The final times come
from the real take.

**Re-timing rule, applied to the chosen take:**
- Each scene length = 0.2 s lead-in + the measured line (first to last voiced sound) + that
  scene's minimum hold from the table below.
- Any time left over goes to the end card.
- The lead-ins (2.0 s) and minimum holds (7.7 s) reserve 9.7 s, so **the assembled speech can run
  at most 50.3 s**. If it runs longer, re-record lines as pickups (as many as needed) or shorten a
  line's wording, starting with the longest, until it fits.
- The provisional table above is a starting layout and isn't fit-checked; scenes 2 to 4 are a
  little tight there. The re-timing rule replaces it.
- Sync beats are placed at the measured times of their cue words.

| Scene | Minimum hold after the line | What the hold is for |
| --- | --- | --- |
| 1 | 0.4 s | Lines brighten, then cut |
| 2 | 0.5 s | Tagline readable |
| 3 | 1.0 s | Paste lands 0.6 s after "Let go", then reads |
| 4 | 0.5 s | Last paste and the Ctrl+V keycap |
| 5 | 0.8 s | Pasted path readable |
| 6 | 1.6 s | Overlay opens 0.6 s after the phrase (the listener waits for a short silence), then stays at least 1.0 s |
| 7 | 0.6 s | Names and terms highlight |
| 8 | 0.6 s | Search result settles |
| 9 | 0.5 s | Last chip |
| 10 | 1.2 s | Hold, then fade to black over the last 0.6 s |

| # | Time | Scene | Visual | On-screen text | VO line | Sync |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 0.0–3.8 | Hook | New art A1 (voice turning into lines of text), slow push-in of 5% or less, anchored left of center so the line tips stay in frame | none | "Your thoughts move faster than your fingers." | The renderer draws an additive cyan glow over the text-line region on "faster" |
| 2 | 3.8–8.3 | Title | Hero art; icon and wordmark animate in | MurmurKey / Hold a key. Say it. It's typed. | "MurmurKey turns speech into text, anywhere on Windows." | Wordmark lands on "MurmurKey" |
| 3 | 8.3–16.5 | Push to talk | Email draft. Right Ctrl keycap. The overlay preview fills word by word, then the text pastes | Hold Right Ctrl and talk. / Let go. It's typed where you were. | "Hold Right Control and talk. Your words appear as you speak. Let go, and they land where you were typing." | Key down on "Hold"; release on "Let go"; paste 0.6 s later |
| 4 | 16.5–22.5 | Everywhere | Three generic windows, side by side, each getting a paste: a chat reply box, a code editor comment, a notes page. Then a small Ctrl+V keycap | Chat. Code. Notes. | "Chat. Code. Notes. If it takes Control V, it takes your voice." | One paste per noun; Ctrl+V keycap on "Control V" |
| 5 | 22.5–29.9 | Hands-free + screenshot | A generic coding-agent prompt (terminal-style window, no brand). Double-tap keycap; overlay "Hands-free listening"; Right Alt flash; overlay shows "[screenshot 1]"; Right Ctrl to finish; the full path lands mid-sentence in the pasted prompt | Double-press for hands-free. / Right Alt adds a screenshot's file path. (detail: For agents that can open local files.) | "Double-press for hands-free. Right Alt adds a screenshot's file path, ready for your coding agent." | Double tap on "Double-press"; flash on "Right Alt"; path visible by "coding agent" |
| 6 | 29.9–37.0 | Wake phrase | Notes window, hands off the keyboard; speech bubble "start transcription"; the overlay opens 0.6 s after the phrase ends | Or don't touch the keyboard at all. (detail: Turn on Wake phrase in Settings. The phrase is yours to change.) | "Hands busy? Turn on the wake phrase, then just say: start transcription." | Bubble on "start transcription"; overlay 0.6 s after it ends (the listener waits for a short silence) |
| 7 | 37.0–43.8 | Your words | Real Settings window (60-second fixture). The dictionary row "pre a → Priya" highlights, then the Names and terms field. A small overlay inset shows "…ask Priya to review…" | Teach it your words. | "Teach it your words. Fix what it mishears, and add the names you use." | Dictionary row on "Fix"; Names and terms on "names" |
| 8 | 43.8–48.6 | History | Real dashboard. A new dictation arrives at the top, and the time-saved card ticks up. Then a search term filters the list | Search your recent dictations. (detail: Kept on your PC. Time saved is an estimate against 80 wpm typing.) | "Your recent dictations, saved and searchable." | New row on "saved"; search on "searchable" |
| 9 | 48.6–55.0 | Private | New art A2 (privacy), with the keycap at its center | Chips, one per phrase: Runs on your PC · No account · No cloud transcription | "Recognition runs on your PC. No account. Your voice stays on your machine." | One chip per sentence |
| 10 | 55.0–60.0 | End card | End art; icon, wordmark, tagline; hold, then fade to black over the last 0.6 s | MurmurKey / Less typing. More room to think. | "MurmurKey. Say it, and it's typed." | Wordmark on "MurmurKey" |

## Voiceover script

113 words, counting hyphenated words and "Control V" as written. That's about 48 to 54 s of
speech at Roos's measured pace, against a ceiling of 50.3 s (see the re-timing rule), so expect a
pickup or two on the longer lines. The scenes are re-timed to the real take (see Storyboard and
timing).

> Your thoughts move faster than your fingers.
>
> MurmurKey turns speech into text, anywhere on Windows.
>
> Hold Right Control and talk. Your words appear as you speak. Let go, and they land where you
> were typing.
>
> Chat. Code. Notes. If it takes Control V, it takes your voice.
>
> Double-press for hands-free. Right Alt adds a screenshot's file path, ready for your coding agent.
>
> Hands busy? Turn on the wake phrase, then just say: "start transcription."
>
> Teach it your words. Fix what it mishears, and add the names you use.
>
> Your recent dictations, saved and searchable.
>
> Recognition runs on your PC. No account. Your voice stays on your machine.
>
> MurmurKey. Say it, and it's typed.

## ElevenLabs voice direction

How direction works in the model we use. The Text to Speech page shows **Eleven v4**, with a
100,000-character limit, Stability (Creative to Robust), Similarity, Clone strength, Language,
Output format, and an Auto-tag button. The v4 docs say:
- delivery is directed with **audio tags in square brackets**, which are not spoken;
- SSML `<break>` tags are **not** supported;
- there are no Style, Speed, or Speaker boost controls;
- IPA between slashes controls pronunciation;
- clone strength 0 is recommended for most uses.

Sources: elevenlabs.io/docs/best-practices/prompting,
elevenlabs.io/docs/overview/capabilities/text-to-speech/eleven-v4, and
elevenlabs.io/docs/api-reference/text-to-speech/convert.

**Settings**

| Control | Value | Why |
| --- | --- | --- |
| Voice | Roos - Kind, Articulate and Confident | Same voice as the 30-second cut, so the promos sound like one brand |
| Model | Eleven v4 | Audio tags need v4 (or v3); the API default, Multilingual v2, ignores them |
| Stability | Middle of the slider (0.5) | Lower drifts between lines; higher goes flat. Nudge one notch toward Creative only if the read sounds flat |
| Similarity | Default (0.75) | Higher costs naturalness |
| Clone strength | 0, if the control appears for Roos | The docs recommend 0 for most uses; the control appears only for eligible professional clones |
| Output format | Highest MP3 offered (44.1 kHz) | We cut and remix it |
| Auto-tag | Off | It adds its own tags; we place ours deliberately |

**How to generate**

- **Whole script, one request.** Pasting the full text keeps tone and pacing continuous, which
  stitching separate generations can't fully match. `Soundtrack.cs` cuts the lines at their
  pauses afterwards.
- **Pauses** come from tags, not SSML: `[long pause]` after every line, plus a blank line, so each
  line has a clean cut point. There's no speed slider in v4, so pacing comes from the text: pause
  tags, full stops, and short sentences.
- **Tags** are few and only describe delivery. The docs warn that some tags are read as sound
  effects, so we avoid sound-like tags such as [laughs] or [sighs]. One narrative cue at the top
  sets the read. Line tags mark only the three places that change tone: the hook, "Hands busy?",
  and the sign-off.
- **Emphasis** comes from sentence shape, not capitals. Capitals add stress, but in a promo they
  tend to sound like shouting.
- **Pronunciation:** "MurmurKey" read correctly in the 30-second take. If a take splits or
  misreads it, replace that one word with IPA, `/ˈmɜːrmərkiː/`, and regenerate. The quotation
  marks stay around "start transcription", so it reads as a phrase someone says.
- **Two takes.** The Text to Speech page includes a couple of regenerations, as long as the text,
  voice, and model stay the same, you stay on the page, and the retry comes within two hours of the
  original generation. Both takes are generated in one sitting. The user picks by ear.
- **Pickups:** if one line misses its scene window or mispronounces, regenerate only that line.
  Use the same settings, with its paragraph alone in the box, and splice it in at that line's cut
  points. There's no need to redo the full read.

**Text to paste.** Tags in brackets are not spoken. The words outside brackets are exactly the
script above.

```text
[Warm, friendly, unhurried narration, like showing a colleague a tool you love]

[warm, confident] Your thoughts move faster than your fingers. [long pause]

MurmurKey turns speech into text, anywhere on Windows. [long pause]

Hold Right Control and talk. Your words appear as you speak. Let go, and they land where you were typing. [long pause]

Chat. Code. Notes. If it takes Control V, it takes your voice. [long pause]

Double-press for hands-free. Right Alt adds a screenshot's file path, ready for your coding agent. [long pause]

[playful] Hands busy? Turn on the wake phrase, then just say: "start transcription." [long pause]

Teach it your words. Fix what it mishears, and add the names you use. [long pause]

Your recent dictations, saved and searchable. [long pause]

Recognition runs on your PC. No account. Your voice stays on your machine. [long pause]

[warmly] MurmurKey. Say it, and it's typed.
```

**Checks on each take.** These use local signal analysis; nobody listens for us. A take that fails
gets a pickup or is regenerated before the user listens.

- **Words.** Whisper transcribes the dry take (voice only, no music). The comparison ignores
  capitals, punctuation, and hyphens, and accepts known spellings of the same words: "murmur key"
  for "murmurkey", "ctrl+v" or "ctrl v" for "control v", "right ctrl" for "right control".
  Whisper only flags mismatches. A clear extra, missing, or repeated word, or a spoken tag,
  fails the take. A waveform can show where speech is but not which word was said, so an
  ambiguous flag isn't settled by analysis. It goes to the user's listening pass, with its
  timestamp.
- **Sync words.** Every cue in the storyboard's Sync column is timed from Whisper's word timings
  on the final assembled dry take, pickups included, scene by scene:
  - "faster";
  - "MurmurKey" (title);
  - "Hold" and "Let go";
  - "Chat", "Code", "Notes", and "Control V";
  - "Double-press", "Right Alt", and "coding agent";
  - "start transcription" and its end;
  - "Fix" and "names";
  - "saved" and "searchable";
  - the starts of "Recognition", "No account", and "Your voice" (privacy chips);
  - "MurmurKey" (end card).

  The renderer places each beat at its measured time, so sync never depends on a guessed pace.
- **Fit.** With the re-timing rule, every scene gets its lead-in, its measured line, and its
  minimum hold, and the total is at most 60 s. A take that doesn't fit gets a pickup of its
  longest line.
- **Cut points.** At each of the nine line boundaries, `silencedetect` must find a pause of at
  least 0.6 s. Pauses inside lines, such as after "Chat.", are shorter and are not cut points.
- **Peaks** stay below 0 dBFS.

## Flow Music prompt

> An instrumental bed, 55 to 60 seconds long, for a software promo with a voiceover on top.
> Modern, warm, optimistic tech: soft electronic pulses, warm analog pads, a sparse plucked synth
> arpeggio in a high register, and a gentle, clean beat. About 100 BPM. No vocals. Leave the voice
> range clear: nothing busy between 300 Hz and 3 kHz. Shape: a sparse intro, then the beat enters
> early; steady and light; one gentle lift in the middle; a little calmer near the end; resolve to
> a clean final chord that rings out. No drops, no risers, no long fade-out.

**Choosing and placing the take:**
- Choose the music take after the voiceover is timed, so the end card's start is locked.
- Find the final chord. The last large level rise (ffmpeg `astats` per 0.1 s) is only a
  candidate, since a drum hit also makes one. Confirm it in a spectrogram (ffmpeg
  `showspectrumpic`): a chord shows as sustained, stacked harmonics that decay smoothly, and a
  hit shows as a short broadband stripe. The user's listening pass confirms it too.
- Use a take whose final chord starts at or after the locked end-card start and no later than
  58 s. Generate another take otherwise.
- The bed starts at 0 s, so the chord lands during the end card and rings into the fade to black
  over the last 0.6 s. If the track ends before 60 s, the end card holds over its ring-out.
- The bed is never cut before its final chord. If it runs past 60 s, only the ring-out is
  trimmed.
## Key art

Reuse the existing `docs/concepts/promo-key-art-hero.png` (title) and `promo-key-art-end.png` (end
card). The mark reference is `docs/concepts/app-icon-concept.png`: three rounded cyan bars,
upright, evenly spaced, and centered on the navy cap. The tall one is in the middle.

New art, made by Luna in the same style (dark navy, cyan glow, keycap motif, no text, 16:9):

- **A1, hook** (`docs/concepts/promo60-key-art-hook.png`): sound turning into writing. A soft cyan
  voice wave flows in from the left and passes the glowing keycap. It leaves on the right as light
  lines that read as text: a common left edge, different lengths like the end of a paragraph, and
  rounded tips that end inside the frame. The left third stays dark.
- **A2, privacy** (`docs/concepts/promo60-key-art-private.png`): the keycap on a desk inside a
  subtle, translucent glass dome, with faint voice waves contained inside it, in a dark room. The
  left third stays clear for the caption chips. No padlocks, clouds, or network icons.

## Animation build

The renderer in `promo/` grows a 60-second timeline beside the 30-second one, selected with a
flag: `PromoVideo` scenes and a `Soundtrack` line table.

**New drawn scenes:**
- the "everywhere" montage: three generic windows and a Ctrl+V keycap;
- the coding-agent prompt window;
- the overlay inset and highlight rings over Settings;
- the time-saved tick drawn over the dashboard card;
- the privacy caption chips.

**New captures**, from a 60-second fixture with generic names only:
- Settings, with the dictionary `pre a → Priya`, `shiv on → Siobhan`, `um → (removed)` and
  names and terms `Priya, Siobhan, Sam`;
- the dashboard before the new dictation, after it, and with a search term entered.

Existing scenes are reused with new timings. Until the voiceover exists, scene timings follow this
storyboard. After it's generated, they're re-timed to the real take, the way the 30-second cut
was.

## Generation results

**Council:** 3 rounds.
- Claude Opus approved at 9/10 on every artifact.
- GPT Sol ended at 8/10 on A to D and 9/10 on E and F. Its round-3 findings were all applied.
- Gemini's seat was out of quota.
- The user chose to proceed without a fourth round.

**Voiceover:** ElevenLabs produced two versions from one request.
- **Take 1** (`promo/audio/voiceover60-take1.mp3`, 50.6 s file, voice from 0.12 to 50.43 s) is used.
  - Pauses of 0.7 s or more fall at all nine line boundaries.
  - It peaks at -7.4 dBFS.
  - The words match the script, except that Whisper heard "where you **are** typing" for "were".
    That's an ambiguous flag for the user's listening pass, at about 14.2 s in the take and about
    15.2 s in the video.
- **Take 2** was rejected. It opens with a chuckle, and several boundary pauses are only about
  0.5 s.

**Timing:**
- The measured speech totals about 43 s, under the 50.3 s ceiling.
- The re-timing rule gave the end card all 7.5 s left over, which would have made an 11-second
  hold. Instead, about 0.67 s was added to each of scenes 1 to 9, and the end card is 5.2 s.
- Cue words were placed from Whisper's word timings on the dry take (see `PromoVideo.Sixty.cs`).

**Music:** Flow Music's "MurmurKey" (58.0 s, `promo/audio/music60-murmurkey.mp3`).
- Level and spectral analysis show the drums stopping at 55.0 s and a sustained tonal chord
  (350 to 700 Hz, low spectral flatness) from 55.2 s, until an abrupt end at 57.6 s.
- The bed starts 1 s into the video, so the chord begins at about 56.2 s, after the end card
  starts at 54.8 s. The abrupt end is faded over 0.6 s.
