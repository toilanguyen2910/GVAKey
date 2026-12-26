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
  <a href="#features--tính-năng">Features</a> ·
  <a href="#screenshots--ảnh-giao-diện">Screenshots</a> ·
  <a href="#keyboard-cheat-sheet--bảng-phím-tắt">Cheat Sheet</a> ·
  <a href="#build-from-source--tự-build">Build</a> ·
  <a href="#license">License</a>
</p>

---

## Why GVAKey? · Vì sao làm GVAKey?

Typing German (`ä, ö, ü, ß`) on Windows with a US keyboard usually forces uncomfortable compromises:

- Windows' built-in German layout flips to **QWERTZ** (swapping `Y` and `Z` and relocating `- / ; ' [ ]`), slowing down English, Vietnamese, and coding.
- **US-International** turns `'`, `"`, and `` ` `` into dead-keys.
- Running a separate German typing utility alongside **UniKey / EVKey** creates two competing `WH_KEYBOARD_LL` hooks, causing duplicated letters and dropped backspaces in Chrome, Word, and Zalo.

**GVAKey** puts **DE / VI / EN** inside a single native C# `.NET 10` WPF executable with one clean keyboard hook — no conflicts, zero cloud/API dependencies, zero telemetry.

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
  - Single-hook architecture (`WH_KEYBOARD_LL` + `LLKHF_INJECTED` guard + batched `SendInput`).
- **German (`DE`) — Three Zero-Memorization Presets**
  - **Smart Telex-DE (default):** `ae → ä`, `oe → ö`, `ue → ü`, `sz → ß` (`SZ → ẞ`). Automatically protects German diphthongs & exceptions (`neue`, `Feuer`, `bauen`, `Mauer`, `Pause`, `bequem`, `Quelle`, `aktuell`, `Poet`, `Poesie`, `Wasser`, `müssen`, `dass`). Repeat-key undo (`aee → ae`, `szz → sz`). Optional `ss → ß` toggle (OFF by default).
  - **German Keymap (US-Safe):** `[ ; ' - → ü ö ä ß` (`Shift` for `Ü Ö Ä ẞ`), keeps `Y`/`Z` in US positions (QWERTZ swap optional). Hold `Right Alt` on `[ ; ' -` to emit raw US punctuation (`E-Mail`, `U-Bahn`, quotes).
  - **Viet-Telex DE:** `aw → ä`, `ow → ö`, `uw → ü`, `sz → ß` for Vietnamese Telex muscle memory.
  - **Global `Right Alt` quick chords** work across all 3 modes (`DE / VI / EN`).
- **Vietnamese (`VI`) — Built-in Daily Replacement for UniKey/EVKey**
  - Full **Telex** (including standalone `w → ư` with `ww → w` undo) and **VNI** support.
  - Modern (`hoà, thuý`) vs traditional (`hòa, thúy`) tone placement toggle.
  - Smart English-word auto-restore on Space (`with`, `word`, `window`, `server`, `class`, `github`, `focus`, `delete`).
- **Offline German Learning Utilities**
  - **Quick `der / die / das` Lookup Popup (`Ctrl + Alt + D`):** captures selected text (restores clipboard cleanly) or opens an instant search bar backed by **918 curated Goethe A1–B2 nouns** with plural forms, Vietnamese + English meanings, and German example sentences. Supports ASCII fallback (`Strasse` / `strase` → `Straße`).
  - **Offline German TTS:** one-click pronunciation via Windows SAPI (`de-DE` voice pack when installed).
  - **Editable Macros (Gõ tắt):** expands triggers on word boundary before English auto-restore (`mfg`, `lg`, `zB`, `dh`, `vdiv`, `ggf`, `bzw`, `usw` — collision-free defaults).
  - **Floating Character Bar (`Ctrl + Alt + K`):** non-activating (`WS_EX_NOACTIVATE`) keycap strip (`ä ö ü Ä Ö Ü ß ẞ € „ “`) that injects straight into the active app without stealing focus.
- **Ergonomics & Appearance**
  - **Braun / Dieter Rams Graphite UI** with 3 built-in 16:9 wallpapers (`Braun Studio`, `Berlin Dusk`, `Typist Rain`), `Pure Graphite`, and custom image import (`PNG / JPG / WEBP`) with live **Scrim Opacity (30%–95%)** and **Blur (0–24 px)** sliders.
  - Per-app smart exclusion (`Code.exe`, `WindowsTerminal.exe`, `cmd.exe`, `powershell.exe`, `devenv.exe` auto-switch to `EN` and restore on leave).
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

Get the latest Windows x64 binaries from [GitHub Releases](https://github.com/toilanguyen2910/GVAKey/releases):
- **`GVAKey-win-x64-portable.exe` (~1.85 MB):** lightweight single file (requires .NET 10 Desktop Runtime).
- **`GVAKey-win-x64-standalone.exe` (~167 MB):** self-contained single file (runs on any Windows 10/11 PC with zero extra installs).

---

## Build From Source · Tự build

Requirements: Windows 10/11 (x64) and **.NET 10 SDK**.

```powershell
git clone https://github.com/toilanguyen2910/GVAKey.git
cd GVAKey

# Run unit tests (83 tests covering DE, VI, macros, dictionary, settings)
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
├── src/
│   ├── GVAKey.Core/        # Pure C# DE/VI engines, macro coordinator, offline JSON dictionary, settings store
│   └── GVAKey.App/         # Native WPF UI, Win32 WH_KEYBOARD_LL/SendInput hook, tray, OSD, TTS, wallpapers
├── tests/
│   └── GVAKey.Core.Tests/  # xUnit suite (83 tests)
├── docs/
│   ├── design-spec.md      # Technical & visual design specification
│   └── github-actions-release.yml  # Ready-to-enable CI release workflow
└── assets/
    ├── brand/              # Umlaut G SVGs, PNG, GVAKey.ico, banner, brand board
    ├── wallpapers/         # 01-braun-studio.jpg, 02-berlin-dusk.jpg, 03-typist-rain.jpg
    └── screenshots/        # Real WPF screenshots
```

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
- Released under the [MIT License](LICENSE).
