# Product Direction

## Product statement

MurmurKey is a Windows-native voice input system for turning speech into useful
text wherever a user can type. Its present implementation is a local
push-to-talk tray utility. The broader product can include dictation, editing,
transformation, reusable voice workflows, transcription, and accessible
computer control if those directions are chosen explicitly.

## Product principles

These are proposed principles and require owner confirmation:

1. **The user's words are durable.** A failed paste, interrupted process, or
   shutdown must not silently destroy recoverable dictation.
2. **Privacy behavior is legible.** Users can tell what is recorded, processed,
   stored, logged, transmitted, and deleted.
3. **Voice input is reversible.** Cancel, undo, retry, recopy, and correction
   paths are first-class.
4. **Feedback is immediate but unobtrusive.** Recording, processing, success,
   failure, and download states are distinguishable through accessible visual
   and optional audio feedback.
5. **Power does not require mystery.** Automatic formatting, context use,
   replacements, and commands expose their inputs and effects.
6. **Windows integration is reliable.** Text insertion, focus preservation,
   startup, updates, microphone changes, sleep/resume, and multiple displays are
   treated as core product behavior.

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

1. Is offline/local processing a permanent promise, a default, or one selectable
   backend among local and cloud options?
2. Is MurmurKey dictation-focused, or should full Windows voice navigation and
   command/control be a product goal?
3. Is transcript history desirable? If so, should audio ever be retained, what
   is the default retention, and is encryption required?
4. May app/text-field context be read to improve formatting? What consent and
   per-application exclusions are required?
5. Should generative rewriting be built in? If yes, may it use cloud providers,
   user-supplied API keys, local models, or all of these?
6. Is this an open-source personal utility, a distributable consumer product,
   an enterprise-capable product, or some combination?
7. Which Windows versions, CPU architectures, and minimum hardware are support
   targets?
8. Which languages and professional domains require first-class quality
   guarantees?
