# Privacy Policy

**Project:** GVAKey (`https://github.com/toilanguyen2910/GVAKey`)  
**Last updated:** 2026-12-28

GVAKey is designed as a local-first Windows keyboard utility. It collects **no analytics, no telemetry, no remote crash reports, and no keystroke logs**.

## 1. Local-Only Data Processing
- **Keystrokes:** Keystrokes intercepted by the Windows low-level keyboard hook (`WH_KEYBOARD_LL`) are processed strictly in transient in-memory word buffers to apply German/Vietnamese character transformations and macros. Buffers are cleared immediately on word boundaries, shortcuts, mouse clicks, and window switches. Keystrokes are never written to disk or transmitted over the network.
- **Offline Dictionary & TTS:** The embedded 918-noun German `der / die / das` dictionary and Windows SAPI text-to-speech run 100% offline.
- **Settings & Macros:** User preferences, macro definitions, and excluded-app lists are stored locally in `%AppData%\GVAKey\settings.json` (or beside `GVAKey.exe` when `portable.flag` is present).
- **Clipboard Capture (`Ctrl + Alt + D`):** Only when you explicitly invoke the Quick Lookup shortcut, GVAKey temporarily backs up common clipboard formats in memory, sends `Ctrl + C` to capture the highlighted word, and immediately restores the previous clipboard without saving it to disk or sending it anywhere.
- **Conflicting IME & Layout Detection:** GVAKey reads local process names and the active foreground window's Windows keyboard layout ID solely to warn if a competing Vietnamese keyboard hook (such as EVKey or UniKey) or a conflicting Windows German/Vietnamese layout is active. This information is never stored or transmitted.
- **Local Crash Diagnostics:** Unhandled exceptions are appended locally to `%AppData%\GVAKey\crash.log` (or beside `GVAKey.exe` when `portable.flag` is present) with version, OS/.NET info, and stack trace only — **never keystrokes**. Logs stay on your machine, are automatically trimmed locally, and are only copied to your clipboard if you explicitly click **Copy chẩn đoán** in Settings.

## 2. Network Requests (GitHub Releases Update Check)
GVAKey does not transfer any personal data, user identifiers, or usage telemetry to any server.

The **only** outbound network communication GVAKey performs is with GitHub for application updates:
- **Update check (toggleable):** When **Hệ thống → Tự kiểm tra cập nhật nền qua GitHub Releases** (`AutoCheckUpdates`, enabled by default) is ON, GVAKey sends a read-only HTTPS `GET` request to `https://api.github.com/repos/toilanguyen2910/GVAKey/releases/latest` shortly after startup and every 30 minutes to compare the latest release tag against the running version. Only a generic `User-Agent: GVAKey` header is sent.
- **Full offline opt-out:** Turning **Tự kiểm tra cập nhật nền qua GitHub Releases** OFF disables all automatic network requests. In that mode, GVAKey makes zero outbound connections unless you explicitly click **Kiểm tra cập nhật**.
- **Update download (explicit user confirmation only):** Downloading a release executable and `SHA256SUMS.txt` from `https://github.com/toilanguyen2910/GVAKey/releases/...` occurs only after you explicitly click **Có (Yes)** on the update confirmation dialog.

Requests to GitHub are subject to the [GitHub Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

## 3. Build & Code Signing Metadata (CI Only — End Users Unaffected)
During automated release builds on GitHub Actions (`.github/workflows/release.yml`), if SignPath code signing is enabled, technical build provenance metadata (repository name, commit SHA, build run ID, and unsigned/signed artifact hashes) is exchanged between GitHub Actions and SignPath.io in accordance with the [SignPath Privacy Policy](https://signpath.io/privacy-policy). This occurs strictly in CI at release time and never on end-user machines.

## 4. Third-Party Components
The distributed `GVAKey` Windows executables (`GVAKey.Core` and `GVAKey.App`) ship with **zero third-party NuGet packages** — only Microsoft .NET 10 / Windows system libraries (`WPF`, `Windows Forms`, `Win32 P/Invoke`, `Windows SAPI`).

## 5. Contact
Questions or privacy concerns can be opened via [GitHub Issues](https://github.com/toilanguyen2910/GVAKey/issues) or [GitHub Security Advisories](https://github.com/toilanguyen2910/GVAKey/security/advisories/new).
