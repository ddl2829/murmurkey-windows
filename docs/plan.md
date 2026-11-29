# Product and Engineering Plan

This plan contains no MVP boundary and no automatic “later” bucket. It describes
the full known opportunity space, dependencies, and decisions. Release scope is
chosen explicitly by the product owner.

## Current baseline

Implemented:

- Windows tray lifecycle and global push-to-talk gesture.
- Default-device microphone capture with delayed activation.
- Managed local `whisper.cpp` runtime and model downloads.
- Selectable Whisper models and advanced engine settings.
- Marker filtering, whitespace normalization, clipboard paste, notifications,
  and daily logs.
- Dashboard with searchable transcript history (latest 500), copy, clear-all,
  word totals, and a time-saved estimate.
- Application-lifetime cancellation, child-process termination, temporary-file
  cleanup, orderly shutdown, and recovery of serialized processing after
  failure.
- Windows-targeted automated cancellation/recovery tests and self-contained
  `win-x64` publishing.

Known baseline limitations are catalogued in
[requirements.md](requirements.md) and [experience.md](experience.md). Open
findings from the latest code audit are in [audit.md](audit.md).

## Decision queue

These decisions change architecture or user promises and should be answered
before their dependent systems are finalized:

1. Supported Windows versions, architectures, and minimum hardware?
2. Primary audiences, languages, domains, and accessibility commitments?
3. Local diagnostics, crash reporting export, and transcript-safe logging
   policy?
4. Extension surface: snippets only, writing macros, scripts, plugins, CLI/API?

## Capability workstreams

Workstreams may proceed together when their interfaces are agreed. Ordering
below expresses dependencies, not release priority.

### Product foundations

- Confirm product principles, audiences, platform support, privacy promise, and
  success measures.
- Define status/error vocabulary and acceptance criteria format.
- Establish decision records and requirement-to-test traceability.

### Capture and interaction

- Device selection/test, level metering, waveform, VAD, toggle mode,
  pause/resume, cancellation, long-form capture, and wake phrase.
- Specify interruption behavior for sleep, lock, calls, device removal, and
  shutdown.

### Recognition platform

- Local recognition-engine contract, model manifest/integrity, progress, language,
  translation, streaming, diarization, timestamps, hardware acceleration, and
  performance benchmarks.

### Vocabulary and shaping

- Dictionary, spoken/written forms, replacements, snippets, formatting levels,
  self-correction, manually selected profiles, code dictation, and deterministic
  text shaping without application or text context.

### Delivery and recovery

- Target capture, UI Automation/direct insertion adapters, clipboard fallback
  and restoration, focus safety, paste verification, undo, retry, and durable
  recovery queue.

### History, notes, and transcription

- Plaintext local storage/retention, transcript revisions, strictly temporary
  recovery audio, search, scratchpad, file/meeting transcription, exports, and
  statistics.

### Writing commands and automation

- Dictation/writing-command separation, editing commands, deterministic text
  macros, CLI/local API, and extension trust model. General Windows navigation
  is not part of the product direction.

### Desktop product

- Onboarding, recording overlay, state/error surfaces, settings redesign,
  startup, single instance, portable/offline installation, optional signed
  releases, updates/rollback, diagnostics, localization, and accessibility.

### Quality, privacy, and operations

- Speech datasets, application compatibility matrix, fault injection, soak
  tests, accessibility testing, performance budgets, supply-chain controls,
  redaction, support bundles, and release verification.

## Documentation expansion needed

- Concrete user personas and top workflows after owner answers.
- Per-feature acceptance criteria and test matrices.
- Architecture decision records for each item in the decision queue.
- Supported application/control compatibility matrix.
- Speech quality benchmark dataset specification.
- Installer, update, signing, release, rollback, and support runbooks.
- Contributor setup, governance, licensing, reproducible-build, and release
  provenance documentation.
- Data schema, migration, retention, deletion, and recovery specifications.
- Accessibility conformance target and manual test protocol.
- Localization/language support matrix.
- Licensing inventory for code, runtime binaries, and models.

## Next planning session

1. Answer the decision queue without reducing the overall feature inventory.
2. Turn selected product promises into measurable requirements.
3. Choose one or more end-to-end capability slices for detailed design.
4. For each slice, identify dependencies, failure states, privacy effects,
   migration needs, and verification before implementation.
