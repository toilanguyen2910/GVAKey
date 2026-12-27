# Security Policy

## Supported Versions

| Version | Supported |
| :--- | :---: |
| `1.1.x` | Yes |
| `< 1.1` | No |

## Reporting a Vulnerability

Please do **not** open a public issue for security vulnerabilities.

Instead, report privately through **GitHub Private Vulnerability Reporting / Security Advisories** on this repository:
https://github.com/toilanguyen2910/GVAKey/security/advisories/new

Include:
- Steps to reproduce or a minimal proof of concept
- Affected version (`GVAKey-win-x64-portable.exe` or `GVAKey-win-x64-standalone.exe`)
- Windows version (e.g., Windows 11 23H2)

You can expect an initial response within **7 days**.

## Privacy & Keyboard Hook Scope

Because GVAKey is a Windows typing utility, it installs a low-level keyboard hook (`WH_KEYBOARD_LL`) solely to transform German (`ä, ö, ü, ß`) and Vietnamese (`Telex / VNI`) keystrokes in real time.

- **Zero keystroke logging:** Keystrokes are processed purely in a transient in-memory word buffer and cleared immediately on word boundaries, shortcuts, mouse clicks, and window switches.
- **Zero network / telemetry:** GVAKey makes no outbound network requests and stores only user preferences/macros locally in `%AppData%\GVAKey\settings.json` (or beside the `.exe` when `portable.flag` is present).
- **Clipboard use:** only when you press `Ctrl + Alt + D`, GVAKey briefly writes a random sentinel, sends `Ctrl + C` to copy the highlighted text, then restores the previous clipboard (common text, rich text, HTML, image and file formats) without saving it to disk.
