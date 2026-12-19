# Privacy and Security

## Current data behavior

Verified against the current code:

- Microphone audio is written to a WAV file in the Windows temporary directory.
- Audio is passed to a local `whisper-cli` process and deleted after processing.
- Whisper models and the runtime are downloaded from public HTTPS endpoints.
- Settings are plaintext JSON in `%LocalAppData%\MurmurKey`.
- Daily plaintext logs are retained indefinitely unless the user removes them.
- Logs include paths, settings/model metadata, raw transcripts, filtered
  transcripts, and exception details.
- Accepted text replaces the Windows clipboard and is pasted into the currently
  focused application. The clipboard data carries `CanIncludeInClipboardHistory`
  and `CanUploadToCloudClipboard` set to 0, so Windows clipboard history and
  cloud clipboard sync skip it. The dashboard's manual copy action does not set
  these formats.
- The latest 500 accepted transcripts are retained in plaintext `history.json` under `%LocalAppData%\MurmurKey`, with timestamps, elapsed time, and paste status. Clear history removes these records but does not remove diagnostic logs.
- With the opt-in wake phrase, the microphone stays open while idle; each burst of speech is held in memory, written to a temporary WAV, transcribed locally to look for the start phrase, and deleted. Its text is not logged or saved; each check logs only its length, word count, and result.
- There is no account, telemetry, cloud transcription, or deliberate audio history in the current implementation.

## Local/offline product invariant

MurmurKey must remain fully functional without an account, cloud inference, or
network connectivity. Audio, transcripts, transformations, vocabulary, history,
diagnostics, and analytics remain on the user's device.

Network access may be used only for an explicit user-initiated acquisition
workflow such as downloading an application update, recognition runtime, or
model. Every downloadable artifact also needs a documented offline installation
path so an air-gapped machine can be provisioned from verified files. Product
features must not quietly introduce remote inference, remote telemetry, cloud
sync, hosted account requirements, or third-party API keys.

The open-source personal-utility model also excludes license checks,
subscriptions, account identity, organization administration, and
enterprise-policy reporting. Optional update checks must be explicit,
disableable, and replaceable by fully offline manual installation.

## Transcript and audio storage decision

Current history uses a 500-result cap, search, copy, and confirmed clear-all. The duration-based retention and other controls below are product requirements, not shipped behavior.

Local transcript history is enabled by default. Users must be able to search,
export, selectively delete, clear, and configure retention for that history.
The default retention period is 30 days from successful transcription
completion. Expiration uses UTC timestamps and cleanup runs at startup and at
least daily. Deletion must include derived search indexes and other product-owned
copies.

Transcript history is intentionally stored unencrypted under the current
Windows user's LocalAppData. Its confidentiality depends on Windows account and
filesystem access controls. MurmurKey must disclose that other processes running
as the user, administrators, profile backups, forensic tools, or anyone with
access to the profile files may read it. The application must not label this
storage “secure” or “encrypted.”

Retention settings should include immediate/no-history storage, common bounded
durations, indefinite retention, and a custom duration. Changing to a shorter
duration must clearly preview and then delete newly expired records.

Audio is never retained as history. A temporary audio file may exist only while
recording, transcribing, or recovering an interrupted/failed transcription. It
must be deleted immediately after successful transcription or explicit discard,
and crash recovery must reconcile and delete abandoned files after their
recovery window.

## Immediate documentation/implementation concern

Raw transcript logging conflicts with a strong privacy posture. Before broader
distribution, choose and document one of:

- never log transcript content;
- log content only behind an explicit temporary diagnostic mode;
- redact by default with a user-reviewed support export; or
- another policy with a clear threat model and retention limit.

Paths and exception text can also contain sensitive names or document
information and need a redaction policy.

## Data-control requirements

For each category—audio, raw transcript, shaped transcript, correction,
vocabulary, snippets, history, metrics, and crash data—document:

1. purpose;
2. local or remote processing;
3. storage location and encryption;
4. default and configurable retention;
5. training/analytics use;
6. export and deletion;
7. third parties and regions;

“Privacy mode,” “cloud sync,” and “training consent” are separate choices and
must not be conflated.

## Threats and controls

- **Binary/model supply chain:** signed release manifests, cryptographic hashes,
  pinned origins, license records, atomic promotion, and rollback.
- **Archive traversal:** validate extracted paths remain below the staging
  directory.
- **Clipboard exposure:** minimize residence time, restore prior formats when
  safe, and avoid clipboard for sensitive/direct-insertion-capable targets.
- **Wrong-target insertion:** capture target identity, detect focus changes,
  block password/secure controls, and require confirmation when uncertain.
  Keep target identity transient and do not pass it to recognition/shaping or
  write it to history/logs.
- **Privilege boundaries:** do not inject into elevated processes silently;
  never solve this by broadly elevating MurmurKey.
- **Writing command execution:** separate bounded editing/formatting commands
  from dictated content, preview destructive text effects, and preserve undo.
- **Secrets:** use Windows credential protection for API keys/tokens; never put
  them in settings, logs, snippets exports, or command lines.
- **Local history:** restrict files to the current user where Windows supports
  it, avoid permissive ACLs, disclose plaintext storage, and make deletion
  verifiable.
- **Plugins/scripts:** capability permissions, provenance, isolation, update
  trust, and revocation.
- **Diagnostics:** structured redaction, user preview, bounded retention, and
  opt-in transmission.

## Security and privacy decisions needed

- Which aggregate statistics may be computed and retained locally?
