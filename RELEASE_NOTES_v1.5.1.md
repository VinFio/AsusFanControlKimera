# AsusFanControlKimera v1.5.1 Release Notes

Release date: 2026-12-22

## Summary

v1.5.1 focuses on startup reliability, diagnostic visibility, safer settings
migration, and automatic language selection across the installer and UI. It does
not change fan-control algorithms, curve logic, hardware access, or safety
protections.

> **Note regarding GitHub issue #5:** This release improves startup diagnostics
> and error reporting to help investigate startup failures, but it does **not**
> claim that GitHub issue #5 has been definitively resolved. Its original root
> cause remains unconfirmed.

## What's Changed

### Improved startup reliability and error reporting
- Added structured error handling and clearer localized dialogs for unexpected
  startup exceptions, UAC elevation failures, handshake creation failures,
  `PsExec` timeouts, and unconfirmed `SYSTEM` launches.
- `PsExec` stdout and stderr are captured into bounded buffers during launch,
  flushed briefly after exit, logged, and truncated into error dialogs when
  needed (along with the `PsExec` exit code).
- Authenticode signature verification now reports specific failure details
  (`WinVerifyTrust` error code, untrusted publisher subject, or verification
  exception) in startup diagnostics for both installed and candidate `PsExec`
  copies.
- Unhandled UI and `AppDomain` exceptions are also recorded to the startup log.
- Startup error dialogs include the active startup log path so users know where
  to look for diagnostic details.

### SYSTEM initialization verification
- Before launching `PsExec`, the elevated launcher creates privileged per-launch
  named events (`Global\AsusFanControlKimera.StartupReady.<id>` and
  `Global\AsusFanControlKimera.StartupFailed.<id>`) restricted to `SYSTEM` and
  `Administrators`.
- The elevated process waits up to 30 seconds for `PsExec` to exit and up to
  45 seconds for the `SYSTEM` instance to confirm initialization (or signal a
  startup failure).
- If another instance already holds the single-instance mutex, the launcher
  still receives a ready signal so it does not report a false startup timeout.
- Privileged settings writes in the `SYSTEM` process are deferred until after
  the single-instance mutex is acquired.

### Automatic installer language selection
- Detects the user's Windows UI culture at startup and automatically selects
  Italian (`it`/`it-*`) or Russian (`ru`/`ru-*`), with English as the default
  fallback for all other cultures.
- Forwards language context across UAC elevation, `PsExec` launch, and restarts
  so installer prompts and early dialogs match the user's language.
- Manually chosen preferences from **Options > Language** are persisted per user
  (`HKCU\Software\AsusFanControlKimera\Language` /
  `HKU\<SID>\Software\AsusFanControlKimera\Language`) and preserved across
  updates and restarts.
- Localization lookup falls back to English when a key is missing in another
  language, and legacy language settings are guarded against being overwritten
  by a different user.
- Added localized strings in Italian, English, and Russian for the new startup
  error, log hint, and migration-warning messages.

### Improved settings migration protection
- Marked `UpgradeRequired` with `NoSettingsVersionUpgrade` and centralized
  settings migration in `Settings.EnsureMigrated()`.
- If upgrading previous settings or saving the migrated state fails, Kimera
  keeps `UpgradeRequired` enabled so migration is retried on the next startup,
  suspends subsequent `Settings.Save()` calls for that session, disables
  **Reset Settings**, and displays a warning dialog to protect existing
  settings, curve profiles, and fan curves.

### Startup diagnostic logging
- Added automatic startup diagnostic logging (`kimera-startup.log`) independent
  of the `Options > Debug` setting:
  - Non-elevated processes write to
    `%LOCALAPPDATA%\AsusFanControlKimera\kimera-startup.log` using a local
    mutex without weakening `ProgramData` permissions.
  - Elevated Administrator and `SYSTEM` processes write to
    `%PROGRAMDATA%\AsusFanControlKimera\kimera-startup.log` in the protected
    `ProgramData` folder using a privileged cross-process mutex.
- Startup logs include process IDs (`[pid=...]`), retry transient I/O errors,
  rotate at 1 MB (retaining approximately 768 KB) via atomic replacement, and
  continue protecting against symlink/junction/hard-link replacement.
- The existing optional runtime log
  `%PROGRAMDATA%\AsusFanControlKimera\kimera-debug.log` remains controlled by
  `Options > Debug`.

### Backward compatibility with previous installed versions
- When launching a pre-existing installed executable from a newer portable
  copy, Kimera inspects the target binary for handshake marker support before
  enabling startup verification. Older installed versions (such as v1.5.0) are
  launched without handshake verification so they continue to start normally.
- Existing settings, curve profiles, tray icon preferences, and scheduled task
  configuration remain compatible with upgrades from prior versions.

## Upgrade & Verification Notes
- **Package contents:** `AsusFanControlKimera.exe`,
  `AsusFanControlKimera.exe.config`, `AsusWinIO64.dll`, `README.md`, `LICENSE`,
  and `THIRD_PARTY_NOTICES.md`. `PsExec.exe` is not bundled.
- **Checksums:** Verify archive integrity with
  `AsusFanControlKimera-v1.5.1.zip.sha256` (distributed alongside the ZIP).
- **Requirements:** 64-bit Windows 10/11, .NET Framework 4.7.2 or later, ASUS
  System Control Interface v3, Administrator privileges, and Microsoft-signed
  `PsExec.exe`.
- **Privacy:** When sharing `kimera-startup.log` or `kimera-debug.log` publicly,
  redact personal information such as Windows usernames, profile paths, SIDs,
  and hostnames.
