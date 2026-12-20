# Product Direction

MurmurKey is a Windows tray utility for local dictation: hold a shortcut, speak, and the text lands where you were typing. It is a personal tool with a public source repository, released under the [MIT License](../LICENSE). It has no account, subscription, hosted service, or telemetry.

## Principles

1. **Recognition is local.** Audio is transcribed on the user's PC. The network is used only to download a missing runtime or model.
2. **The user's words are not lost to a failed paste.** Every accepted transcript is saved to history whether or not the paste succeeds, so it can be copied from the dashboard.
3. **Audio is temporary.** Recordings exist only while they are being transcribed and are never kept as history.
4. **Text shaping is deterministic.** Filtering, dictionary corrections, and spoken commands give the same output for the same transcript and settings. MurmurKey does not summarize, rewrite, or change tone with a generative model.
5. **Privacy behavior is documented.** What is stored, logged, and downloaded is described in [privacy-security.md](privacy-security.md).
6. **Defaults work; experts can tune.** The default shortcut, model, and engine settings need no configuration. Engine paths, arguments, and threads live on the Advanced tab.

## Non-goals

- General Windows voice control: app switching, clicking, scrolling, or window management.
- Generative rewriting of dictated text.
- Using application identity or on-screen text to shape transcripts. A hands-free Right Alt screenshot is saved only so its path can be inserted; it is never fed to recognition.
- Retaining audio as history.
