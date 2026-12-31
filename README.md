<p align="center">
  <img src="assets/brand/banner.png" alt="GVAKey — German · Vietnamese · English keyboard for Windows" width="100%"/>
</p>

<h1 align="center">GVAKey</h1>

<p align="center">
  Lightweight native Windows 3-in-1 keyboard utility (<strong>German · Vietnamese · English</strong>) on US QWERTY — with offline <code>der / die / das</code> dictionary lookup, German TTS pronunciation, editable macros, floating character bar, and customizable Braun-inspired wallpapers.
</p>

<p align="center">
  Bộ gõ 3-trong-1 siêu nhẹ trên Windows (<strong>Đức · Việt · Anh</strong>) giữ nguyên bố cục US QWERTY — kèm từ điển giống danh từ <code>der / die / das</code> offline có đọc phát âm, bảng gõ tắt, thanh ký tự nổi và hình nền tùy biến phong cách Braun / Dieter Rams.
</p>

<p align="center">
  <strong><a href="https://toilanguyen2910.github.io/GVAKey/">Try Smart Telex-DE in your browser →</a></strong>
  &nbsp;·&nbsp;
  <sub><a href="https://toilanguyen2910.github.io/GVAKey/">Dùng thử Smart Telex-DE trực tiếp trên trình duyệt</a></sub>
</p>

<p align="center">
  <a href="https://toilanguyen2910.github.io/GVAKey/"><strong>Live Demo</strong></a> ·
  <a href="#features--tính-năng">Features</a> ·
  <a href="#download--tải-về">Download &amp; Verify</a> ·
  <a href="#screenshots--ảnh-giao-diện">Screenshots</a> ·
  <a href="#keyboard-cheat-sheet--bảng-phím-tắt">Cheat Sheet</a> ·
  <a href="#build-from-source--tự-build">Build</a> ·
  <a href="https://github.com/toilanguyen2910/GVAKey/discussions">Discussions</a> ·
  <a href="#license">License</a>
</p>

<p align="center">
  <img src="assets/demo/gvakey-promo-16x9.gif" alt="GVAKey 16:9 promo demo — Smart Telex-DE typing, Ctrl+Shift 3-in-1 switch, offline der/die/das lookup popup, and Trust badges" width="90%"/>
</p>
<p align="center">
  <sub>Smart Telex-DE (<code>ue → ü</code>, <code>sz → ß</code>, <code>neue</code> protected) · Seamless <code>Ctrl + Shift</code> switch (<code>DE / VI / EN</code>) · Offline <code>der / die / das</code> popup (<code>Ctrl + Alt + D</code>) · <a href="https://toilanguyen2910.github.io/GVAKey/assets/gvakey-promo-16x9.mp4">Watch 1080p MP4 with audio</a></sub>
</p>

---

## Why GVAKey? · Vì sao làm GVAKey?

Typing German (`ä, ö, ü, ß`) on Windows with a US keyboard usually forces uncomfortable compromises:

- Windows' built-in German layout flips to **QWERTZ** (swapping `Y` and `Z` and relocating `- / ; ' [ ]`), slowing down English, Vietnamese, and coding.
- **US-International** turns `'`, `"`, and `` ` `` into dead-keys.
- Running a separate German typing utility alongside **UniKey / EVKey** creates two competing `WH_KEYBOARD_LL` hooks, causing duplicated letters and dropped backspaces in Chrome, Word, and Zalo.

**GVAKey** puts **DE / VI / EN** inside a single native C# `.NET 10` WPF executable with one clean keyboard hook — no conflicts, offline typing & dictionary, zero telemetry.

> Trên Windows, gõ tiếng Đức bằng bàn phím mặc định sẽ đổi sang QWERTZ (lộn phím `Y`/`Z`), còn chạy song song công cụ Đức với UniKey/EVKey lại dễ xung đột hook. **GVAKey** gom cả **Đức (`DE`) · Việt (`VI`) · Anh (`EN`)** vào đúng một file `.exe` gọn nhẹ.

---

## Screenshots · Ảnh giao diện

| Bộ gõ (Typing & Live Keycap Map) | Từ điển Đức offline (`der / die / das`) |
| :---: | :---: |
| ![GVAKey Typing](assets/screenshots/main-typing.png) | ![GVAKey Dictionary](assets/screenshots/dictionary-lookup.png) |

| Tùy biến hình nền (Braun Studio / Berlin Dusk / Custom) | Popup tra nhanh (`Ctrl + Alt + D`) |
| :---: | :---: |
| ![GVAKey Appearance](assets/screenshots/appearance-wallpaper.png) | ![GVAKey Popup](assets/screenshots/popup-lookup.png) |

---

## Features · Tính năng

- **Unified 3-in-1 Engine (`DE / VI / EN`)**
  - Switch with `Ctrl + Shift` (release-triggered so `Ctrl + Shift + T/C/Esc` never collide), `Alt + Z`, `Ctrl + Alt + G`, or clicking the dynamic system tray badge.
  - Single-hook architecture (`WH_KEYBOARD_LL` + `LLKHF_INJECTED` guard + batched `SendInput`) running on a dedicated hook thread, so WPF UI work never delays typing. If Windows refuses to install the hook, GVAKey shows a clear error dialog instead of failing silently.
- **German (`DE`) — Three Zero-Memorization Presets**
  - **Smart Telex-DE (default):** `ae → ä`, `oe → ö`, `ue → ü`, `sz → ß` (`SZ → ẞ`). Automatically protects German diphthongs, hiatus exceptions, and Duden §25 `sz` boundaries (`neue`, `Feuer`, `bauen`, `Mauer`, `Pause`, `bequem`, `Quelle`, `aktuell`, `Poet`, `Poesie`, `Wasser`, `müssen`, `dass`, `Szene`, `Disziplin`). Repeat-key undo (`aee → ae`, `szz → sz`). Optional `ss → ß` toggle (OFF by default — when ON it also rewrites `Wasser → Waßer`, `müssen → müßen`, `dass → daß`, so keep it off unless you intentionally type `ss` for `ß`).
  - **German Keymap (US-Safe):** `[ ; ' - → ü ö ä ß` (`Shift` for `Ü Ö Ä ẞ`), keeps `Y`/`Z` in US positions (QWERTZ swap optional). Hold `Right Alt` on `[ ; ' -` to emit raw US punctuation (`E-Mail`, `U-Bahn`, quotes).
  - **Viet-Telex DE:** `aw → ä`, `ow → ö`, `uw → ü`, `sz → ß` for Vietnamese Telex muscle memory.
  - **Global `Right Alt` quick chords** work across all 3 modes (`DE / VI / EN`).
- **Vietnamese (`VI`) — Built-in Daily Replacement for UniKey/EVKey**
  - Full **Telex** (including standalone `w → ư` with `ww → w` undo, `uơ` / `ươ` smart upgrades, and bracket shortcut undo) and **VNI** parity with UniKey/EVKey.
  - Modern (`hoà, thuý`) vs traditional (`hòa, thúy`) tone placement toggle with live backspace tone repositioning.
  - Smart English-word auto-restore on Space: non-Vietnamese keystroke sequences restore to raw ASCII, plus a curated **568-word English list** for common words and for words where Telex would drop a doubled letter or add a tone (`with`, `word`, `window`, `server`, `class`, `github`, `focus`, `delete`, `password`, `different`, `error`, `message`, `mississippi`, `possess`, `as`, `was`, …).
  - Vietnamese-first rule: a keystroke sequence that is also a common standalone Vietnamese Telex syllable stays Vietnamese even if it spells an English word (`test → tét`, `six → sĩ`, `this → thí`, `there → thể`, `these → thế`, `too → tô`, `rest → rét`). Toggleable in Settings.
- **Offline German Learning Utilities**
  - **Quick `der / die / das` Lookup Popup (`Ctrl + Alt + D`):** captures selected text — backing up and restoring every common clipboard format (text, rich text, HTML, images, copied files), even when the clipboard already holds an image or file — or opens an instant search bar backed by **968 German nouns** with plural forms, Vietnamese + English meanings, and German example sentences. Supports ASCII fallback (`Strasse` / `strase` → `Straße`), nominative plurals (`Straßen`, `Häuser`, `Bücher`), and German dative plurals (`Häusern`, `Büchern`, `Kindern`, `Städten`).
  - **Offline German TTS:** one-click pronunciation via Windows SAPI (`de-DE` voice pack when installed).
  - **Editable Macros (Gõ tắt):** expands triggers on word boundary before English auto-restore (`mfg`, `lg`, `zB`, `dh`, `vdiv`, `ggf`, `bzw`, `usw` — collision-free defaults). Import ready-made JSON packs for formal email, administration, nursing, IT support, and academic phrases; import preserves existing triggers ([pack guide](docs/macro-packs.md)).
  - **Floating Character Bar (`Ctrl + Alt + K`):** non-activating (`WS_EX_NOACTIVATE`) keycap strip (`ä ö ü Ä Ö Ü ß ẞ € „ “ §`) that injects straight into the active app without stealing focus.
- **In-App Updates, IME Conflict Notice & Local Diagnostics**
  - GVAKey checks GitHub Releases on startup and every 30 minutes (can be toggled off in **Hệ thống** if you prefer manual checks only). The button next to the version in the left rail shows **"Bản mới nhất · vX.Y.Z"** or **"Cập nhật vX.Y.Z ngay"**.
  - Clicking update downloads the matching single-file build (portable or standalone) over HTTPS with stall timeout protection, verifies it against the release's `SHA256SUMS.txt`, swaps the exe and restarts automatically.
  - Automatically detects if another Vietnamese keyboard-hook utility (`EVKey`, `UniKey`, `GoTiengViet`, `OpenKey`, `VietKey`) or a Windows German (QWERTZ) / Vietnamese keyboard layout is active alongside GVAKey and shows a light dismissible banner (**Ẩn** or **Không nhắc lại**) to prevent dual-hook or layout conflicts.
  - Keystroke-free local crash logging (`crash.log`) with one-click **Copy chẩn đoán** in **Hệ thống** for structured bug reports.
- **Ergonomics & Appearance**
  - **Bilingual Interface (English / Tiếng Việt):** Auto-detects the Windows display language (Vietnamese on Vietnamese Windows, English on all others) and switches live under **Settings → Interface language** (`Auto / English / Tiếng Việt`) without a restart. Every tab, tray menu, popup, and update dialog follows the selected language.
  - **Braun / Dieter Rams Graphite UI** with 3 built-in 16:9 wallpapers (`Braun Studio`, `Berlin Dusk`, `Typist Rain`), `Pure Graphite`, and custom image import (`PNG / JPG / BMP`) with live **Scrim Opacity (30%–95%)** and **Blur (0–24 px)** sliders.
  - Per-app smart exclusion (`Code.exe`, `WindowsTerminal.exe`, `cmd.exe`, `powershell.exe`, `pwsh.exe`, `devenv.exe` auto-switch to `EN` and restore on leave).
  - Runs as standard user (`asInvoker`, no UAC prompt) with optional `HKCU\...\Run` startup and a one-click **Restart as Administrator** button for elevated terminals.
  - Portable config support: create an empty `portable.flag` beside `GVAKey.exe` to store `settings.json` locally instead of `%AppData%\GVAKey\`.

---

## Keyboard Cheat Sheet · Bảng phím tắt

| Action / Thao tác | Default Hotkey / Phím |
| :--- | :--- |
| Cycle `DE → VI → EN` | `Ctrl + Shift` *(customizable: `Alt + Z`, `Ctrl + Alt + G`)* |
| Quick `der / die / das` lookup popup | `Ctrl + Alt + D` |
| Toggle floating German character bar | `Ctrl + Alt + K` |
| Quick umlauts in **any mode** | `Right Alt` + `a / o / u / s` (`Shift` for uppercase) |
| Euro & German quotes in **any mode** | `Right Alt` + `e` (`€`), `,` (`„`), `.` (`“`) |
| Recover raw US punctuation in US-Safe Keymap | `Right Alt` + `[ / ; / ' / -` |

---

## Download · Tải về

Get the latest Windows x64 binaries from [GitHub Releases (v1.3.4)](https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.3.4) — or [try Smart Telex-DE in your browser first](https://toilanguyen2910.github.io/GVAKey/):

| Edition | Size | Best for / Phù hợp cho |
| :--- | :---: | :--- |
| **`GVAKey-win-x64-portable.exe`** | ~2.48 MB | Lightweight single file if [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) is already installed |
| **`GVAKey-win-x64-standalone.exe`** | ~167 MB | Self-contained single file — runs on any Windows 10/11 PC with zero extra installs *(khuyên dùng nếu máy chưa có .NET 10)* |

> **WinGet packaging:** Validated Windows Package Manager (`winget` 1.6.0) manifests for `1.3.4` are maintained in [`packaging/winget/`](packaging/winget/SUBMIT_WINGET.md) for submission to `microsoft/winget-pkgs`.

### Windows SmartScreen Notice · Lưu ý cảnh báo SmartScreen

Because GVAKey is a free, open-source indie `.exe` distributed without a paid commercial Authenticode code-signing certificate, **Windows Defender SmartScreen** may show *"Windows protected your PC"* on first launch.

- Click **More info → Run anyway** *(Tiếng Việt: **Thông tin thêm → Vẫn chạy**)*.
- Prefer to verify before running? Check the release's [`SHA256SUMS.txt`](https://github.com/toilanguyen2910/GVAKey/releases/download/v1.3.4/SHA256SUMS.txt), review [`SECURITY.md`](SECURITY.md), [`PRIVACY.md`](PRIVACY.md), and [`CODE_SIGNING_POLICY.md`](CODE_SIGNING_POLICY.md), or compile straight from source using `dotnet publish`.

### Verify SHA-256 · Kiểm tra mã băm SHA-256

Official `v1.3.4` checksums are published in [`SHA256SUMS.txt`](https://github.com/toilanguyen2910/GVAKey/releases/download/v1.3.4/SHA256SUMS.txt). Use the file attached to the release to verify either executable:

After downloading an executable and `SHA256SUMS.txt`, verify the file locally in PowerShell before launching:

```powershell
Get-FileHash .\GVAKey-win-x64-portable.exe -Algorithm SHA256
# Compare the result with the portable entry in SHA256SUMS.txt.

Get-FileHash .\GVAKey-win-x64-standalone.exe -Algorithm SHA256
# Compare the result with the standalone entry in SHA256SUMS.txt.
```

---

## Build From Source · Tự build

Requirements: Windows 10/11 (x64) and **.NET 10 SDK**.

```powershell
git clone https://github.com/toilanguyen2910/GVAKey.git
cd GVAKey

# Run unit tests (test count is shown by the runner; coverage includes German Smart Telex-DE + Duden §25 sz guards,
# Vietnamese Telex/VNI parity with UniKey/EVKey, 568-word English auto-restore list,
# word-boundary rules, macros, dictionary, and atomic settings)
dotnet test GVAKey.sln -c Release

# Publish portable single-file exe (~requires .NET 10 Desktop Runtime)
dotnet publish src/GVAKey.App/GVAKey.App.csproj -c Release -r win-x64 `
  --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o dist/portable

# Or publish standalone single-file exe (runs on any Windows 10/11 PC)
dotnet publish src/GVAKey.App/GVAKey.App.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o dist/standalone
```

---

## Project Structure · Cấu trúc mã nguồn

```text
GVAKey/
├── .github/
│   ├── ISSUE_TEMPLATE/         # Bug report & feature/dictionary request templates
│   └── workflows/
│       ├── ci.yml              # CI: build the whole solution + run the xUnit suite on push/PR
│       └── release.yml         # Auto-build portable/standalone + SHA256SUMS.txt & publish GitHub Release on v* tag push
├── src/
│   ├── GVAKey.Core/        # Pure C# DE/VI engines, macro coordinator, offline JSON dictionary, English word list, settings store
│   └── GVAKey.App/         # Native WPF UI, dedicated-thread Win32 WH_KEYBOARD_LL/SendInput hook, tray, OSD, TTS, wallpapers
├── tests/
│   ├── GVAKey.Core.Tests/  # xUnit suite: DE/VI parity, Duden §25 sz guards, EN auto-restore, plural/dative dictionary, IME conflict detector, macros, atomic settings, UI language
│   └── GVAKey.App.Tests/   # xUnit suite: clipboard privacy/backup/sentinel polling, Medium-IL mutex/event ACL, global hotkeys, SendCtrlC & numpad hook routing
├── packaging/
│   └── winget/             # Validated winget 1.6.0 manifests (1.0.0–1.3.4) & submission guide
├── docs/
│   ├── index.html          # GitHub Pages landing page & live browser Smart Telex-DE demo
│   ├── robots.txt          # Search engine crawl rules for GitHub Pages
│   ├── sitemap.xml         # XML sitemap for Google Search Console
│   ├── design-spec.md      # Technical & visual design specification
│   ├── launch-kit.md       # Community announcement drafts (Reddit, HN, PH, VN, Shorts)
│   └── signpath-signing.md # SignPath Foundation OSS code-signing checklist & release.yml integration guide
├── assets/
│   ├── brand/              # Umlaut G SVGs, PNG, GVAKey.ico, banner, brand board
│   ├── demo/               # gvakey-promo-16x9.gif & gvakey-demo.gif (README animated showcase)
│   ├── wallpapers/         # 01-braun-studio.jpg, 02-berlin-dusk.jpg, 03-typist-rain.jpg, 04-newyear-2027.jpg
│   └── screenshots/        # Real WPF screenshots
├── CODE_SIGNING_POLICY.md  # Code signing scope, build provenance & team roles (SignPath Foundation)
├── LICENSE                 # MIT License (Copyright (c) 2026 toilanguyen2910)
├── NOTICE                  # Attribution & brand/logo usage notice for forks
├── PRIVACY.md              # Privacy policy (zero telemetry, offline typing, toggleable update check)
└── SECURITY.md             # Security policy & responsible disclosure guide
```

---

## Good to Know · Lưu ý

- GVAKey maps physical keys as **US QWERTY**. Keep the Windows keyboard layout on US while typing.
- Vietnamese-first: valid Vietnamese Telex syllables stay Vietnamese in `VI` mode (see above). Turn off **Tự khôi phục từ tiếng Anh** if you want pure Telex with no English restore.
- Injected keystrokes (on-screen keyboard, remote tools, other macro apps) are ignored on purpose to prevent recursion. GVAKey must run at the same or a higher integrity level as the target app — use **Chạy lại với quyền Admin** for elevated windows.
- Clipboard backup is best-effort for exotic custom clipboard formats. Text, rich text, HTML, images and copied files are preserved; a format that cannot be cloned is skipped.

---

## Community & Feedback · Cộng đồng & Góp ý

- **Questions, ideas, or missing German nouns?** Join [GitHub Discussions](https://github.com/toilanguyen2910/GVAKey/discussions).
- **Found a typing bug, exception word, or app conflict?** Open a structured [Bug Report](https://github.com/toilanguyen2910/GVAKey/issues/new?template=bug_report.md) or [Feature Request](https://github.com/toilanguyen2910/GVAKey/issues/new?template=feature_request.md).

---

## Brand Identity · Nhận diện thương hiệu

**Umlaut G** — pure geometric vector mark (zero `<text>`, zero filters, `100/100` SVG audit) pairing a bold Bauhaus circular `G` with twin Braun amber German umlaut dots (`¨`). Designed with [`kaankiziltug/logo-design-skill`](https://github.com/kaankiziltug/logo-design-skill).

| Logo Concepts (v2) | Final Identity in Use |
| :---: | :---: |
| ![GVAKey Logo Concepts](assets/brand/logo-concepts.png) | ![GVAKey Brand Board](assets/brand/brand-board.png) |

---

## Credits & License

- Logo design methodology informed by [kaankiziltug/logo-design-skill](https://github.com/kaankiziltug/logo-design-skill).
- UI visual direction informed by **unslop** by Damir Sokolovsky ([@heydamir](https://x.com/heydamir)), licensed under CC BY 4.0.
- Source code is released under the [MIT License](LICENSE) (`Copyright (c) 2026 toilanguyen2910`). The supplemental German dictionary resource is separately licensed under CC BY-SA 4.0; see [NOTICE](NOTICE) and [dictionary data provenance](docs/dictionary-sources.md). [Macro-pack import guide](docs/macro-packs.md) and [next-release copy draft](docs/release-draft-vi-en-de.md).
- Name, **Umlaut G** logo, and official release attribution are governed by [NOTICE](NOTICE) — forks or derivative builds should use a distinct name and icon.
