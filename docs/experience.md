# Experience and State Model

This document describes target behavior and current gaps; its journey and state requirements are not claims that every state is implemented.

## Core dictation journey

1. User focuses a target text control.
2. User activates a configured gesture or control.
3. MurmurKey acknowledges activation within a defined latency.
4. Recording feedback identifies the selected microphone and input level.
5. User completes, cancels, pauses, or is interrupted.
6. MurmurKey preserves captured audio only until transcription succeeds, the
   user discards it, or a recoverable failure is resolved.
7. Recognition and optional shaping produce inspectable text.
8. MurmurKey inserts text into the intended target or offers copy/retry/edit.
9. The transcript is added to local history and remains undoable/recoverable
   according to the selected transcript-retention policy. Audio is deleted.

## Target observable states

| State | Target user information and actions |
| --- | --- |
| Ready | Active shortcut/profile, microphone availability, model readiness |
| Preparing assets | Asset name, size, progress, disk destination, cancel/retry |
| Armed delay | Activation acknowledged; release cancels without recording |
| Recording | Microphone, level, elapsed time, pause/finish/cancel |
| Processing | Stage and progress where measurable; cancellation remains available |
| Inserting | Intended target; safe fallback if focus changed |
| Success | Subtle confirmation; undo/copy available |
| No speech | Clear non-error outcome; retry and microphone diagnosis |
| Recoverable failure | Preserve audio/text; retry, copy/save, diagnostics |
| Blocking failure | Explain missing permission/device/disk/runtime and direct remediation |
| Shutting down | Stop capture, cancel work, preserve recoverable data, then exit |

## Current state feedback

- The tray icon carries a corner badge per activity (none when ready; red
  listening; blue preparing or transcribing; orange needs attention), and the
  tooltip names the state, so color is never the only cue.
- The dashboard status band shows the same state as the app icon's voice bars,
  tinted per state, beside the status text. The bars move like a level meter
  while listening unless Windows animation effects are turned off. The overlay
  shows the same bars. The band is a polite live region for screen readers.
- History rows use relative dates ("Today", "Yesterday"); the transcript detail
  shows the exact local time and offset. Rows that were not pasted are marked
  in amber text.

## Current behavior that needs a product decision

- A tap under 0.3 s is discarded silently except for logs (two taps start hands-free mode).
- New dictations are ignored while asset download or transcription is active.
- The clipboard is replaced and not restored.
- A simulated paste and trailing space are sent to whichever app is focused at
  insertion time.
- Transcripts, including accepted text, are written to plaintext diagnostic
  logs.
- The dashboard retains the latest 500 accepted transcripts, including failed paste attempts, with search and copy actions. This is not crash recovery for in-flight work.
- Recognized line breaks are flattened by default; optional spoken commands can insert a new line or paragraph.

Each behavior may be intentional, configurable, or replaced, but it should not
remain an undocumented accident.

## Settings information architecture

Proposed sections:

- **General:** launch at login, update channel, language/UI preferences.
- **Activation:** push-to-talk, toggle, cancel, profiles, conflict detection.
- **Audio:** device, test/level, channel/rate defaults, cue volume.
- **Recognition:** backend, model, language, translation, vocabulary.
- **Formatting:** verbatim/cleanup level, punctuation, replacements, snippets.
- **Insertion:** target tracking, clipboard restoration, trailing whitespace,
  transient focus safety, and no retained target metadata.
- **History and storage:** 30-day default transcript retention, configurable
  alternatives, clear unencrypted-storage disclosure, export, immediate
  deletion, and temporary-audio recovery/deletion.
- **Privacy:** audio-only recognition/shaping, explicit artifact downloads,
  local statistics, and redaction.
- **Accessibility:** visual/audio feedback, overlay, contrast, timing.
- **Advanced:** runtime paths, arguments, threads, diagnostics.

Advanced engine paths and raw CLI templates should not dominate the default
settings experience, but must remain available for expert control.

## Failure contracts to specify

- What happens to audio when transcription fails?
- How many automatic retries occur, and which failures are retryable?
- What happens if focus changes before insertion?
- How does a user recover text after paste fails or the target rejects input?
- What happens when the selected microphone disappears mid-recording?
- What happens when disk space runs out during model download or recording?
- How are corrupt/incompatible models detected and repaired?
- Can the user exit immediately, or does “Exit” wait while showing shutdown
  progress and a force-exit option?
- How are interrupted dictations recovered after a process or system crash?
