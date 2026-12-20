# Capability Requirements

This is a capability inventory, not a release plan. Status describes current
code; the requirement outline may include work that is not implemented.

## 1. Capture and activation

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Global push-to-talk | Implemented | Configurable key or modified key gesture; recording starts after a 100 ms hold; presses under 0.3 s are discarded as taps. |
| Tap-to-toggle dictation | Partial | Double-press starts hands-free recording and the next press ends it; 30-minute timeout. No cancel gesture yet. |
| Separate cancel shortcut | Planned | Discard or preserve the current audio according to an explicit recovery policy. |
| Multiple shortcuts/modes | Planned | Bind different gestures to dictation profiles, commands, notes, or languages. |
| Microphone selection | Partial | Settings lists recording devices and remembers the choice by name; an unplugged choice falls back to the Windows default with a notice. Input testing is absent. |
| Input level and waveform | Planned | Accessible live feedback for silence, clipping, and wrong-device diagnosis. |
| Voice activity detection | Planned | Trim silence and optionally start/stop hands-free without losing intentional pauses. |
| Long-form recording | Planned | No arbitrary short-utterance assumption; pause/resume, duration, and interruption recovery. |
| Audio format configuration | Partial | Sample rate and channels are configurable; compatibility guidance and validation are absent. |
| Wake phrase | Partial | Opt-in, configurable start and stop phrases (default "start transcription" and "stop transcription"), recognized locally by Whisper on utterances cut by a level detector, with tolerant matching. No false-positive measurements or battery targets yet. |

## 2. Speech recognition

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Local `whisper.cpp` transcription | Implemented | Managed Windows runtime and selectable Whisper models; the model stays loaded in a loopback `whisper-server`, with `whisper-cli` fallback. |
| Model management | Partial | Automatic download exists; progress, size, checksum/signature verification, uninstall, disk planning, and compatibility reporting are absent. |
| Multiple recognition engines | Planned | Provider interface for interchangeable local engines with capability and hardware metadata. |
| Streaming transcription | Partial | The overlay shows a provisional preview that updates continuously, re-transcribing the audio since the last committed pause back to back (a chunk commits after 4 s at a pause, or at 12 s); the pasted text always comes from a final pass. |
| Language selection | Partial | Multilingual model names exist, but language selection/detection and quality contracts do not. |
| Translation | Planned | Source/target language controls and preservation requirements. |
| Speaker separation | Planned | File/meeting workflows with diarization and speaker correction. |
| Timestamps | Planned | Segment/word timestamps for history, exports, captions, and media transcription. |
| Specialized vocabulary | Partial | Dictionary of heard → written corrections, edited as a list in Settings (whole word, case-insensitive, single pass). Names and terms, plus every correction's replacement, are passed to Whisper as a prompt for phrase biasing. Import/export is absent. |
| Personal adaptation | Planned | Learn from explicit corrections with opt-in storage and reset/export controls. |

## 3. Text shaping and voice editing

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Silence/marker suppression | Implemented | Marker-only bracketed or parenthesized lines are not pasted. |
| Whitespace normalization | Implemented | Transcript lines are flattened into a single normalized line. |
| Punctuation and paragraph policy | Partial | Opt-in "new line" and "new paragraph" commands. Still to decide: verbatim versus cleaned text, spoken punctuation, and formatting preservation. |
| Self-correction handling | Partial | Opt-in "scratch that" deletes the unfinished sentence, or the previous one when nothing new was said. Off by default because it cannot tell a literal use apart. |
| Profanity policy | Planned | User-controlled filtering; never silently alter content without a documented setting. |
| Replacements | Planned | Deterministic word/phrase substitutions with preview, ordering, and escaping rules. |
| Snippets/templates | Planned | Voice-triggered reusable text, variables, dates, clipboard values, and safe secrets handling. |
| Profiles | Planned | Manually selected punctuation, cleanup, language, model, replacement, snippet, and formatting settings without application-context detection. |
| Voice edit commands | Planned | Select, delete, replace, undo, redo, and transform dictated or existing text. |
| Generative rewriting | Not a product goal | MurmurKey does not summarize, rewrite, restructure, or alter tone using a generative model. |
| Code-aware dictation | Planned | Symbols, casing, indentation, identifiers, code vocabulary, and editor-specific insertion. |

## 4. Text delivery and recovery

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Clipboard plus simulated paste | Implemented | Overwrites clipboard, sends `Ctrl+V`, then sends a space. |
| Reliable direct insertion | Planned | Prefer UI Automation, accessibility APIs, or target-specific adapters where supported. |
| Clipboard restoration | Planned | Preserve user clipboard formats and restore safely after confirmed insertion. |
| Focus preservation | Planned | Detect target control at capture start and avoid pasting into a changed or unsafe target. |
| Paste verification | Planned | Detect insertion success without collecting unrelated text; offer copy/retry on failure. |
| Undo last insertion | Planned | Reversible application-aware undo with a safe clipboard fallback. |
| Recovery queue | Planned | Retain failed/interrupted audio only until transcription can finish or the user discards it; retain recovered text in transcript history. |
| Last dictation actions | Planned | Copy, retry transcription, reinsert, edit, report problem, and delete. |
| Terminal/elevated app support | Planned | Define security boundaries and behavior across integrity levels and raw terminals. |

## 5. History, notes, and files

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Dictation history | Partial | Implemented: searchable local list of the latest 500 transcripts with paste status, copy, and clear-all (no expiry or export yet). Target: searchable unencrypted local transcript records enabled by default, retained for 30 days unless configured otherwise, with status, export, and deletion; do not store source-app identity. |
| Audio retention | Not a product goal | Audio is never retained as history; temporary audio survives only as long as active processing or recovery requires it. |
| Scratchpad/voice notes | Planned | Dictate without a target field; organize, search, edit, copy, and export. |
| File transcription | Planned | Audio/video import, queueing, progress, cancellation, formats, timestamps, and diarization. |
| Meeting capture | Planned | Device/system audio policy, consent indicators, speaker handling, and exports. |
| Export/API/CLI | Planned | Plain text, Markdown, JSON, captions, automation hooks, and stable schemas. |
| Statistics | Partial | Implemented: dashboard word totals and time-saved estimate. Target: words, duration, speed, latency, corrections, and local-only analytics controls. |

## 6. Writing commands and automation

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Deterministic writing commands | Planned | Explicit grammar for editing, formatting, insertion, snippets, and dictation control, separated from spoken content. |
| Custom writing macros | Planned | Text expansion and bounded text-editing workflows with preview and undo. |
| General Windows navigation | Not a product goal | MurmurKey does not provide app switching, clicking, scrolling, window control, grids, or number overlays. |
| Plugin/extension model | Planned | Versioned writing/transcription capabilities, least privilege, signing/trust, discovery, and failure isolation. |
| CLI and local API | Planned | Dictate, transcribe, query history, manage models/settings, and integrate with automation tools. |

## 7. Application experience

| Capability | Status | Requirement outline |
| --- | --- | --- |
| Tray application | Implemented | Open dashboard (menu or double-click), settings, config file, logs folder, and exit actions. |
| First-run onboarding | Planned | Microphone permission/test, model choice/size, shortcut practice, privacy summary, and successful trial dictation. |
| Recording overlay | Partial | A small status overlay and optional live transcript preview are implemented. It has no waveform, cancel action, or elapsed-time display. |
| Download manager | Planned | Progress, pause/cancel/retry, disk requirements, checksums, and actionable errors. |
| Start at login | Planned | User-controlled, observable, and resilient startup registration. |
| Notifications/sounds | Partial | Start cue and balloons exist; independent sound/visual controls and completion/cancel cues are absent. |
| Updates | Planned | Signed releases, update channel, release notes, rollback, and offline/manual installation. |
| Diagnostics/support bundle | Planned | Redacted logs, versions, devices, model metadata, opt-in export, and no transcript leakage by default. |
| Settings import/export/reset | Planned | Versioned schema, migration, backup, validation, and selective reset. |
| Open-source contributor experience | Planned | Reproducible setup, architecture/contribution guides, issue templates, test commands, dependency licenses, and release provenance. |

## 8. Accessibility and internationalization

- All controls must be keyboard accessible with visible focus and usable names.
- Screen readers must announce recording, processing, completion, failure, and
  cancellation without relying on transient balloons.
- Audio cues need visual alternatives; visual cues need nonvisual alternatives.
- Support high contrast, text scaling, reduced motion, color-independent state,
  and multi-monitor/DPI changes.
- Shortcut capture must detect conflicts and provide alternatives for users who
  cannot hold multiple keys.
- Voice-only Windows operation is not a MurmurKey goal. Dictation workflows must
  still be accessible to keyboard, switch, and screen-reader users.
- UI strings, layouts, casing, bidirectional text, locale formats, and model
  availability must be localization-ready.

## 9. Reliability and lifecycle

- Every active stage is cancellable and shutdown waits for owned work.
- Child processes and temporary files are cleaned after success, failure,
  cancellation, crash recovery, and update.
- Device loss, sleep/resume, session lock, network loss, disk-full, denied
  permissions, corrupt models, and target-app exit have defined outcomes.
- A failed operation must not poison later dictation.
- Single-instance behavior and concurrent invocation policy must be defined.
- Settings writes and history storage must be atomic and migration-safe.
- Recovery artifacts must be discoverable and governed by retention policy.
- Transcript expiration is measured from successful transcription completion in
  UTC. Cleanup runs at startup and at least daily, and removes expired content
  from the primary store and derived search indexes.
