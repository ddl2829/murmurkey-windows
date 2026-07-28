# Competitive Landscape

Reviewed July 27, 2026. This is a feature signal, not an instruction to copy
competitors or accept their privacy/design choices.

## Capability signals

| Product | Notable documented capabilities | Planning implication |
| --- | --- | --- |
| Wispr Flow | Cross-app dictation, transcript history, dictionary, snippets, styles, scratchpad, context awareness, voice editing, retry/copy recovery, storage/training controls | Plan history, recoverability, vocabulary, and reusable text as coherent systems while deliberately avoiding application/text context. |
| Superwhisper | Local and cloud models, modes, offline use, 100+ languages, translation, context-aware formatting, long recordings, diarization, file transcription, CLI/MCP, search/export/stats | Avoid coupling MurmurKey to one engine or short push-to-talk clips; define provider, file, automation, and history contracts. |
| Aqua Voice | Windows cross-app dictation, automatic formatting, dictionary, custom instructions, history, languages, replacements | Profiles, formatting rules, vocabulary, replacements, and history are expected power-user capabilities. |
| VoiceInk | Offline processing, direct cursor insertion, custom vocabulary, replacements, app/site modes | Offline competition raises the bar for insertion reliability; MurmurKey profiles remain manually selected rather than inferred from app/site identity. |
| Dragon Professional | Specialized vocabulary, transcription, playback, voice commands, macros, workflow automation | Professional voice writing requires correction, spoken/written forms, and bounded text automation—not accuracy alone. |
| Windows Voice Typing / Voice Access | System-provided dictation, editing commands, broad Windows control, accessibility positioning | MurmurKey must clearly exceed built-in dictation while integrating cleanly alongside dedicated Windows voice-control tools. |

## Sources

- [Wispr Flow product overview](https://docs.wisprflow.ai/articles/2772472373-what-is-flow)
- [Wispr Flow desktop and mobile navigation](https://docs.wisprflow.ai/articles/5096240724-navigating-the-wispr-flow-app-desktop-ios-and-android)
- [Wispr Flow data controls](https://wisprflow.ai/data-controls)
- [Superwhisper voice-to-text modes](https://superwhisper.com/docs/modes/voice)
- [Superwhisper transcription](https://superwhisper.com/transcribe)
- [Superwhisper CLI and MCP](https://superwhisper.com/blog/cli-mcp)
- [Aqua Voice Windows](https://aquavoice.com/windows)
- [Aqua Voice user guide](https://aquavoice.com/guide)
- [VoiceInk offline dictation](https://www.voice-ink.com/)
- [VoiceInk feature overview](https://tryvoiceink.com/features)
- [Dragon Professional v16 data sheet](https://dragon.nuance.com/shared/data-sheets/ds-dragon-professional-v16-en-us.pdf)
- [Microsoft Windows voice typing](https://support.microsoft.com/en-US/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc)
- [Microsoft Windows Voice Access](https://support.microsoft.com/en-us/accessibility/windows/voice-access/use-voice-access-to-control-your-pc-author-text-with-your-voice)

## Differentiation directions to decide

These can coexist; the owner should decide which become product promises:

- Auditable fully local/offline behavior with no account and user-owned
  models/data.
- A complete open-source utility whose builds, configuration, history, and
  models are not coupled to a subscription or hosted service.
- Windows-native reliability and low overhead rather than a web-shaped desktop
  shell.
- Exceptional target-aware insertion and recovery across terminals, editors,
  browsers, remote desktops, and elevated applications.
- An open recognition/provider pipeline rather than a locked model.
- Developer-grade profiles, code dictation, CLI, local API, and automation.
- Accessibility-conscious dictation and correction without claiming general
  Windows voice control.
- Transparent text transformations with raw/shaped revisions and no unexplained
  rewriting.
- Portable, searchable, user-owned history and vocabulary with explicit
  plaintext-storage disclosure.

## Competitive questions to test with users

- Which local engine/model combinations meet latency and accuracy targets on
  each supported hardware class?
- Do users want verbatim text, automatic cleanup, or controllable levels?
- Is direct insertion materially more trusted than clipboard paste?
- Which transcript recovery feature prevents the most re-speaking: searchable
  history, automatic retry, or a visible last-dictation card?
- How quickly can users switch manual profiles without application detection?
- Which deterministic replacements, snippets, and editing commands cover the
  highest-value workflows without generative rewriting?
- How close can audio-only recognition and deterministic shaping get to
  context-aware competitors without collecting application or text context?
