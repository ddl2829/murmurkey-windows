# Product Direction

## Product statement

MurmurKey is a Windows-native dictation and voice-writing system for turning
speech into useful text wherever a user can type. Its present implementation is
a local push-to-talk tray utility. The broader product includes dictation,
editing, transformation, reusable writing workflows, notes, and transcription.
It does not aim to provide general Windows navigation or replace a full
voice-control accessibility system.

MurmurKey is a personal dictation utility with a public source repository. No
LICENSE file has been added, so its reuse terms are not specified. The current
implementation has no commercial service, subscription, account, licensing
server, or enterprise-management dependency.

## Product principles

These principles guide product decisions:

1. **Local and offline is a product invariant.** Dictation, recognition,
   transformation, storage, diagnostics, and normal use happen on the user's
   device without a network service or account.
2. **The user's words are durable.** A failed paste, interrupted process, or
   shutdown must not silently destroy recoverable dictation.
3. **Privacy behavior is legible.** Users can tell what is recorded, processed,
   stored, logged, transmitted, and deleted.
4. **Voice input is reversible.** Cancel, undo, retry, recopy, and correction
   paths are first-class.
5. **Transcripts are recoverable; audio is ephemeral.** Local transcript
   history is enabled by default. Audio exists only while required to process or
   recover an active dictation and is never retained as history.
6. **Feedback is immediate but unobtrusive.** Recording, processing, success,
   failure, and download states are distinguishable through accessible visual
   and optional audio feedback.
7. **Power does not require mystery.** Automatic formatting, replacements, and
   commands expose their inputs and effects.
8. **Text shaping is deterministic.** MurmurKey does not summarize, rewrite,
   restructure, or change tone with a generative model. Given the same
   transcript, settings, dictionary, replacements, and commands, shaping
   produces the same result.
9. **Windows integration is reliable.** Text insertion, focus preservation,
   startup, updates, microphone changes, sleep/resume, and multiple displays are
   treated as core product behavior.
10. **The utility stays usable without proprietary services.** Source, build
    instructions, configuration formats, and releases should remain usable
    without a hosted account or service.

## Candidate audiences

The product owner needs to decide which groups are primary, but the requirements
should remain capable of serving all selected groups:

- People who write messages, documents, notes, and prompts throughout the day.
- Developers dictating prose, code comments, commands, and technical language.
- Writers and knowledge workers producing long-form text.
- Users with repetitive strain injury, limited mobility, dyslexia, or other
  accessibility needs.
- Professionals with specialized vocabulary or privacy requirements.
- Multilingual users and people who translate while dictating.
- Users who need offline operation or low-connectivity reliability.

## Jobs to be done

- Insert a short, accurate utterance into the focused control.
- Dictate long-form content without holding a key continuously.
- Correct, undo, retry, or recover a dictation without re-speaking it.
- Apply punctuation, paragraphs, capitalization, and formatting intentionally.
- Use names, jargon, abbreviations, and preferred spellings consistently.
- Expand a spoken phrase into reusable text or an action.
- Transform selected or dictated text by voice.
- Transcribe an existing audio/video file or a live meeting.
- Work in multiple languages and optionally translate.
- Understand performance, storage, privacy, and model tradeoffs.
- Operate the computer by voice when keyboard or mouse use is difficult.

## Success measures to define

Avoid a single “accuracy” number. Establish representative datasets and measure:

- Word error rate, proper-noun accuracy, punctuation, formatting, and semantic
  preservation by language, microphone, noise level, and domain.
- Time from hotkey press to recording feedback.
- Time from release to visible text, including percentiles and model/hardware.
- Paste success rate by target application and control type.
- Recovery rate after transcription, insertion, download, and device failures.
- Crash-free sessions, orphan process count, and temporary-file cleanup.
- CPU, memory, disk, battery, model size, and download bandwidth.
- Accessibility task completion with keyboard-only, screen reader, high
  contrast, reduced motion, and voice-only use.
- User correction rate and repeated vocabulary errors.

## Decisions needed from the product owner

1. Which Windows versions, CPU architectures, and minimum hardware are support
   targets?
2. Which languages and professional domains require first-class quality
   guarantees?
