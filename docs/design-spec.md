# GVAKey — Design Specification

**Project:** `GVAKey` (German · Vietnamese · Anh Key)  
**Target Platform:** Windows 10 / 11 (x64)  
**Workspace Path:** `d:\THU LAT VAT VOI KN\GVAKey\`  
**GitHub Target (after local verification & confirmation):** `toilanguyen2910/GVAKey` (MIT License)  
**Status:** Updated to match the as-built v1.3.3 code (live Auto/EN/VI bilingual WPF interface, EVKey/UniKey & Windows German/Vietnamese layout conflict banner, local keystroke-free crash diagnostics, HTTPS-only & stall-timeout SHA-256 self-updater, timed hook-thread invoke, plural & dative-plural German dictionary lookup, privacy-aware full-format clipboard backup, Medium-IL single-instance sync, curated English restore list, macro-pack import, 2,129 automated tests, CI/Release workflows).

---

## 1. Intent & Why

Vietnamese users who study or work with German on Windows currently face a frustrating choice:
- Windows' built-in German keyboard switches to **QWERTZ**, swapping `Y` and `Z` and relocating punctuation keys (`-`, `/`, `;`, `'`, `[`, `]`), constantly tripping up coding, English, and Vietnamese typing.
- **US-International** injects dead-keys (`'`, `"`, `` ` ``) that interfere with normal punctuation.
- Running a separate German typing utility alongside **UniKey / EVKey** creates two competing `WH_KEYBOARD_LL` hooks, causing duplicated characters, dropped backspaces, and broken typing inside Chrome, Edge, Word, and Zalo.

**GVAKey** solves this with a single lightweight native Windows `.exe` tray utility combining **German (`DE`)**, **Vietnamese (`VI`)**, and **English (`EN`)** input in one unified keyboard engine — paired with zero-bloat offline German learning utilities (`der/die/das` quick lookup + TTS, German macros, floating character bar) and an industrial Braun/Dieter Rams visual design with built-in and user-customizable app wallpapers.

---

## 2. Goals, Non-Goals & Anti-Goals

### Goals
1. **Zero-conflict 3-in-1 typing (`DE / VI / EN`)** in a single native Windows keyboard hook, switched seamlessly via `Ctrl + Shift` (customizable) or tray click.
2. **Forgiving, zero-memorization German typing** on US QWERTY with Smart Telex-DE as default, 1-click switch to US-safe German Keymap or Viet-Telex DE, global `Right Alt` quick chords, and a live visual keycap cheat-sheet inside the app.
3. **Reliable daily Vietnamese Telex/VNI typing** so users do not need UniKey/EVKey open alongside GVAKey.
4. **Offline German learning companions** requiring zero internet or API keys: instant `der/die/das` + plural + Vietnamese/English meaning popup with Windows TTS pronunciation, editable German macros, and a non-focus-stealing quick character bar.
5. **Distinctive, legible visual craft (`/design` + `/unslop`)**: Braun/Dieter Rams graphite + muted amber interface, custom brand logo/icon `.ico`, 3 bespoke built-in wallpapers, and user-selectable custom wallpaper with scrim/blur legibility controls.
6. **Clean open-source release package**: well-structured C# `.NET 10` WPF repo, unit tests for typing engines, bilingual README (`EN + VI`), README banner & real screenshots, MIT license, and GitHub Actions workflow building portable `.exe` artifacts.

### Non-Goals (v1.0)
- macOS or Linux support (Windows native first).
- Cloud sync, user accounts, telemetry, or online LLM/API dictionary dependencies.
- Full-sentence translation or grammar correction.
- Rich text macro formatting (plain Unicode text expansion only).

### Anti-Goals (Failure even if code compiles)
- **Hook interference or lag**: breaking `Ctrl+C/V/A/Z`, swallowing arrow/navigation keys, recursive re-injection loops, or dropping characters in Chrome/Edge/Word/Zalo.
- **False-positive umlaut corruption**: turning real German words like `neue`, `Feuer`, `bauen`, `Mauer`, `Wasser`, `müssen`, or `dass` into gibberish by default.
- **Focus stealing**: popping up the OSD badge or Character Bar and kicking the user's cursor out of Word/Chrome.
- **AI-slop visuals**: neon purple glows, rainbow gradients, emoji icons in chrome, illegible text floating over raw bright wallpapers, or bloated >100 MB idle RAM in tray.

---

## 3. Core Functional Architecture

### 3.1 Keyboard Hook & Injection Engine (Native Win32 P/Invoke)
- Uses `SetWindowsHookEx(WH_KEYBOARD_LL, ...)` directly (never narrowed to `RegisterHotKey` for typing).
- Ignores injected events (`(hookStruct.flags & LLKHF_INJECTED) != 0`) so GVAKey's own `SendInput` keystrokes never recursively re-enter the state machine.
- Tracks active word buffer; resets buffer cleanly on whitespace, Enter, Tab, Escape, Ctrl/Alt/Win chords, mouse clicks (`WH_MOUSE_LL` or foreground window change), and navigation keys (arrows, Home/End, PgUp/PgDn).
- Text replacement uses batched `SendInput` (`VK_BACK` down/up × N + `KEYEVENTF_UNICODE` down/up for replacement UTF-16 code units).
- **Hook threading:** hooks run on a dedicated background thread with its own Dispatcher/message loop, so WPF UI work never delays the hook callback. If `SetWindowsHookEx` fails, `Start()` returns false and the app shows an error dialog with the Win32 error.
- **Mode Switching**:
  - Default cycle hotkey: `Ctrl + Shift` (triggers on release without other keys pressed, matching UniKey/EVKey muscle memory so `Ctrl + Shift + T` / `Ctrl + Shift + C` NEVER accidentally switch languages!).
  - Selectable switch hotkey: `Ctrl + Shift` (release-triggered, default), `Alt + Z`, or `Ctrl + Alt + G`. Cycle order is fixed `DE -> VI -> EN`.
  - Global `Right Alt` (AltGr) German chord works in **all 3 modes (`DE`, `VI`, `EN`)** (toggleable in Settings):
    - `RAlt + a / A` -> `ä / Ä`
    - `RAlt + o / O` -> `ö / Ö`
    - `RAlt + u / U` -> `ü / Ü`
    - `RAlt + s / S` -> `ß / ẞ`
    - `RAlt + e` -> `€`
    - `RAlt + ,` -> `„` and `RAlt + .` -> `“`

### 3.2 German Typing Engine (`DE`)
Supports 3 selectable presets (1-click switch + live keycap diagram):
1. **Smart Telex-DE (Default):**
   - `ae -> ä`, `oe -> ö`, `ue -> ü`, `sz -> ß` (case-preserving: `Ae`/`AE` -> `Ä`, `Oe`/`OE` -> `Ö`, `Ue`/`UE` -> `Ü`, `SZ` -> `ẞ`).
   - **Diphthong & false-positive protection**: does NOT transform `ue` when preceded by `a` or `e` (`aue` as in `bauen/Mauer/Pause/Frauen`, `eue` as in `neue/Feuer/Abenteuer/teuer/Steuer`) or `q` (`quell/bequem`), and preserves `oe` in `Poesie/Poet/Koeffizient` via a small built-in exception suffix/word list.
   - Optional toggle `ss -> ß` (default **OFF** because modern German uses `ss` in `Wasser`, `müssen`, `dass`, `essen`, `Klasse`, `Tasse`; `sz -> ß` gives 0% accidental collisions).
   - **Repeat-key undo** (UniKey feel): typing `e` right after `ä/ö/ü` restores `ae/oe/ue` (`aee -> ae`, `oee -> oe`, `uee -> ue`); typing `z` right after `ß` restores `sz` (`szz -> sz`).
2. **German Keymap — US-Safe:**
   - Maps punctuation keys on US ANSI keyboard to German positions: `[` -> `ü` (`{` -> `Ü`), `;` -> `ö` (`:` -> `Ö`), `'` -> `ä` (`"` -> `Ä`), `-` -> `ß` (`Shift + -` -> `ẞ`).
   - **Displaced US punctuation recovery (builder call):** holding `Right Alt` with `[ ; ' -` (with or without `Shift`) passes through the original raw US punctuation (`[ { ; : ' " - _`) so hyphens in `E-Mail` / `U-Bahn` and quotes remain 1-chord accessible without switching modes. Displayed clearly as secondary legends on the interactive Keycap Cheat-Sheet.
   - Optional toggle **Swap Y / Z (QWERTZ)** — default **OFF** so Vietnamese/English typists keep `Y` and `Z` in US positions.
3. **Viet-Telex DE:**
   - Familiar to Vietnamese Telex muscle memory with near-zero German word collisions: `aw -> ä`, `ow -> ö`, `uw -> ü`, `sz -> ß` (with repeat-key undo `aww -> aw`, etc.).

### 3.3 Vietnamese Typing Engine (`VI`)
- Supports **Telex** (default) and **VNI** input methods.
- Full standard Vietnamese syllable transform:
  - Vowel/consonant modifiers: `aw -> ă`, `aa -> â`, `ee -> ê`, `oo -> ô`, `ow -> ơ`, `uw -> ư`, `dd -> đ`, plus **standalone `w -> ư`** (`nhw -> như`, `tw -> tư`, with `ww -> w` undo — matching UniKey/EVKey muscle memory; `[`/`]` shortcuts optional, default OFF) and VNI `6/7/8/9`.
  - Tone marks: `s` (sắc), `f` (huyền), `r` (hỏi), `x` (ngã), `j` (nặng), `z` (xóa dấu) (plus VNI `1/2/3/4/5/0`).
  - Proper modern Vietnamese tone placement (`hòa/hoà` toggleable, default modern `hòa`, `thúy`, `tiếng`, `trường`, `người`, `quả`, `giá`).
  - Free-position tone marking (typing tone at the end of a word places it on the proper main vowel and re-places it if the vowel cluster grows).
  - Repeat-key undo (`aa -> â`, `aaa -> aa`; `dd -> đ`, `ddd -> dd`; `as -> á`, `ass -> as`; `ww -> w`).
  - Smart English-word restoration: non-Vietnamese onset/coda clusters restore raw ASCII on Space, plus a curated 568-word English list (`english_common_words.txt`) that also fixes words where repeat-key undo consumed a letter (`password`, `different`, `error`, `mississippi`, `possess`, …) or that would become diacritics (`as`, `was`, …). Vietnamese-first: common standalone Vietnamese Telex syllables (`test`, `six`, `this`, `there`, `these`, `too`, `rest`, …) stay Vietnamese. Toggleable.

### 3.4 Offline German Learning Utilities
1. **Quick `der / die / das` Lookup Popup (`Ctrl + Alt + D`):**
   - If the user has text highlighted in any app, copies selection briefly via `Ctrl+C` (backing up and restoring all common clipboard formats: text, rich text, HTML, images and copied files), trims punctuation, and looks it up immediately; if nothing is selected, opens with focused search bar for instant typing.
   - **Embedded Offline Dictionary**: curated JSON resources (968 German nouns with plural forms, Vietnamese/English meanings and example sentences; supplemental noun morphology is attributed separately under CC BY-SA 4.0):
     - Exact article (`der` / `die` / `das`) with muted color-coded pill (`der` `#5B9BD5`, `die` `#D96B6B`, `das` `#63B383`).
     - Singular + Plural form (e.g., `das Fenster · Pl. die Fenster`).
     - Vietnamese meaning + concise English meaning + short natural German example sentence.
     - Instant fuzzy/prefix search supporting ASCII fallback (`Strasse` / `strase` → `die Straße`), nominative plurals (`Straßen`, `Häuser`, `Bücher`), and German dative plurals (`Häusern`, `Büchern`, `Kindern`, `Städten`).
   - **Offline Pronunciation**: 1-click speaker button powered by Windows SAPI COM (`SAPI.SpVoice`, auto-picks an installed German voice when present; if no German voice is installed, displays a concise 1-line tip to add Deutsch in Windows Speech Settings instead of failing silently).
   - Dismisses automatically on `Esc` or click-outside.
2. **Editable Macros & Non-Activating Character Bar:**
   - **Macros (Gõ tắt):** `GVAKey.Core` tracks parallel `rawBuffer` and `transformedBuffer` per word. On a word boundary (`Space` / `Enter` / `Tab` / punctuation), Macro matching runs **first** against `rawBuffer` (case-insensitive by default, optional per-macro case-sensitive flag) before Vietnamese English-word auto-restore. Active in `DE` mode by default (optional toggle for `DE + VI`). Ships with collision-free defaults (`mfg` -> `Mit freundlichen Grüßen`, `lg` -> `Liebe Grüße`, `zB` -> `zum Beispiel`, `dh` -> `das heißt`, `vdiv` -> `Vielen Dank im Voraus`, `ggf` -> `gegebenenfalls`, `bzw` -> `beziehungsweise`, `usw` -> `und so weiter`) — avoiding real German words like `vielen`. Users can add, delete, enable/disable and reset macros in the Macros tab; macros are stored in `settings.json`.
   - **Floating Character Bar (`Ctrl + Alt + K` or tray toggle)**: compact horizontal bar (`ä  ö  ü  Ä  Ö  Ü  ß  €  „  “  §`) styled with `WS_EX_NOACTIVATE` so clicking any keycap injects the character straight into the user's active document without stealing window focus.

### 3.5 Windows Ergonomics (Builder Defaults — Confirmable by ltn)
- **System Tray Icon**: dynamically rendered high-DPI badge showing `DE` (amber), `VI` (vermilion), or `EN` (cool silver-grey). Left-click cycles mode; double-click opens main window; right-click opens quick context menu (`DE / VI / EN`, Character Bar, Quick Lookup, Open GVAKey, Exit).
- **Mini OSD Badge**: ~1.15s non-activating rounded hardware pill near bottom-right when switching modes (`● DE · Smart Telex`, `● VI · Telex`, `● EN`), toggleable in Settings.
- **Per-App Smart Exclusion**: optional list of executables (defaults: `Code.exe`, `WindowsTerminal.exe`, `cmd.exe`, `powershell.exe`, `devenv.exe`) where GVAKey auto-switches to `EN` and restores your previous mode when switching back to Word/Browser/etc. (toggleable, OFF or ON — default **ON** with clear editable list).
- **Privilege Level & Run at Startup (builder call):** v1.0 manifests as **`asInvoker`** (standard user privilege — no UAC prompt on launch, compatible with `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\GVAKey` startup toggle). Settings includes an explicit **"Restart as Administrator"** action (`runas`) for users who occasionally need to type inside elevated Admin terminals/tools, with a concise tooltip explaining Windows UIPI.
- **Single-Instance Guard:** named `Mutex` + window activation message prevents duplicate hook instances; launching `GVAKey.exe` a second time brings the existing window to front.
- **Settings Persistence**: clean JSON file stored in `%AppData%\GVAKey\settings.json` (or portable `settings.json` beside `.exe` if `portable.flag` exists).
- **In-App Update Check & Self-Update**: the button next to the version in the left rail queries GitHub's latest-release API on startup (3 s delay), every 30 minutes (toggleable via `AutoCheckUpdates` in Settings), and on click. It shows "Bản mới nhất · vX.Y.Z" or "Cập nhật vX.Y.Z ngay". Accepting downloads the matching single-file asset (portable vs standalone detected from the running exe size), verifies SHA-256 against `SHA256SUMS.txt`, then a hidden PowerShell helper waits for the app to exit, swaps the exe, and relaunches. Network errors show a clear message and never block typing.
- **Conflicting IME Detector**: checks running processes in the background on startup and window activation for competing Vietnamese keyboard hooks (`EVKey`, `UniKey`, `GoTiengViet`, `OpenKey`, `VietKey`) and displays a dismissible banner (hide for session or permanently via `DismissedImeConflictWarning`).

---

## 4. Visual Direction (`/unslop` + `/design`)

### 4.1 Five-Line Unslop Direction
- **Product.** A lightweight native Windows 3-in-1 keyboard utility (`DE / VI / EN`) with offline German noun-gender lookup and customizable studio wallpapers for US QWERTY typists.
- **Character.** `tactile, industrial, calm`
- **World.** Precision German industrial deskware (Braun / Dieter Rams): matte anodized graphite surfaces, crisp hairline divisions, warm off-white legends, and a single muted amber hardware indicator.
- **Moments.** (1) The **Wallpaper Canvas** framing the window backdrop — 3 bespoke generated studio/architectural artworks plus user-imported custom images controlled by real-time Darkness Scrim and Blur sliders so controls never lose legibility; (2) An **interactive Keycap Map** showing the active German/Vietnamese bindings that responds tactilely as you type in the built-in live test strip.
- **Signature.** Recessed cylindrical **hardware LED mode dots** (`DE` amber / `VI` vermilion / `EN` graphite) paired with physical **mechanical keycap pills** wherever a keystroke or shortcut appears.

### 4.2 Design Tokens
- **Neutral Ramp (Graphite):**
  - Window Base: `#131417`
  - Raised Panel / Card (over scrim): `rgba(24, 26, 30, 0.86)` (solid `#1A1C20` when wallpaper is off)
  - Recessed Well / Keycap Face: `#22252B` (hover `#2A2E36`, active/pressed `#181A1F`)
  - Hairline Border: `rgba(255, 255, 255, 0.08)` (stronger hairline `0.14` for active focus)
- **Text Roles (3 roles only):**
  - Primary: `#ECEEF2`
  - Secondary: `#9DA3AE`
  - Muted: `#6C727E`
- **Accent & Semantic Roles:**
  - Single Chrome Accent (Braun Amber): `#D89232` (dark ink `#141517` on amber button for >7:1 contrast)
  - Mode / Gender Semantic Tones (muted to fit graphite): `der` `#5B9BD5` · `die` `#D96B6B` · `das` `#63B383` · `VI` `#C85A4B`
- **Typography:** `Segoe UI Variable` (fallback `Segoe UI`) for UI labels + `Cascadia Mono` / `Consolas` for keycaps, hotkeys, and tabular figures. Weights `400` and `500` (`600` only for primary mode indicator). Sentence case everywhere — zero uppercase tracked labels, zero italic emphasis, zero exclamation marks, zero emojis in chrome.
- **Layout & Spacing:**
  - 4px spacing grid, compact desktop utility window (`780 × 540` min, resizable smoothly), left rail navigation (`196px`: `Typing`, `Dictionary`, `Macros`, `Appearance`, `Settings`) + main workspace with top status bar (active mode switcher `DE / VI / EN` + live test strip).
  - Custom frameless dark title bar with subtle window chrome (minimize to taskbar, hide-to-tray `X`), zero neon shadows, zero rainbow gradients.

### 4.3 Brand & Visual Assets (`/design`)
1. **Logo & App Icon (`GVAKey.ico`, `logo.svg`, `logo.png`)**: minimalist matte graphite square keycap silhouette with a recessed double-dot umlaut (`¨`) and subtle amber LED notch — legible from `16×16` tray size up to `512×512` README showcase.
2. **3 Built-in Bespoke Wallpapers** (`Assets/Wallpapers/`):
   - `01-braun-studio.png` — minimal matte dark aluminum desk & architectural shadow geometry with warm amber desk lamp edge light.
   - `02-berlin-dusk.png` — quiet Berlin concrete & warm limestone facade at golden dusk, calm negative space for UI readability.
   - `03-typist-rain.png` — minimalist German study window overlooking overcast slate rooftops with soft warm interior tone.
   - Plus **None (Pure Graphite)** option and **Browse Custom Image...** (`PNG / JPG / BMP`, max 25 MB) with real-time **Scrim Opacity (30%–95%)** and **Blur (0–24px)** sliders.
3. **GitHub Showcase Assets**:
   - `docs/assets/banner.png` (1280×640 GitHub social/README hero banner).
   - Real screenshots of the compiled running WPF app (`main-typing.png`, `appearance-wallpaper.png`, `der-die-das-popup.png`).

---

## 5. Tech Stack, Repo Layout & Build Plan

- **Runtime / Framework:** C# 13 / `.NET 10` (`net10.0-windows`, WPF + WinForms `NotifyIcon`, Windows x64).
- **Zero bloated dependencies:** Native WPF + Win32 P/Invoke (`user32.dll`, `kernel32.dll`, `dwmapi.dll`), `System.Text.Json`, `xUnit` for engine unit tests.
- **Project Structure:**
  ```text
  GVAKey/
  ├── GVAKey.sln
  ├── src/
  │   ├── GVAKey.Core/              # Pure C# typing engines (DE, VI), macros, dictionary search (100% unit-testable)
  │   └── GVAKey.App/               # WPF UI, Win32 WH_KEYBOARD_LL hook, SendInput, Tray, OSD, Popup, TTS, Wallpapers
  ├── tests/
  │   └── GVAKey.Core.Tests/        # Exhaustive xUnit tests for DE edge cases, VI Telex/VNI, macros, dictionary
  ├── assets/                       # Logo SVG/PNG/ICO, 3 wallpapers, GitHub banner, real app screenshots
  ├── .github/workflows/ci.yml      # CI: build solution + run xUnit suite on push/PR
  ├── .github/workflows/release.yml # Auto-release workflow (v* tag -> build, test, SHA256SUMS.txt, GitHub Release)
  ├── LICENSE                       # MIT
  └── README.md                     # Bilingual English + Vietnamese documentation
  ```
- **Packaging:**
  - Local portable publish (`dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true`) for instant lightweight `.exe` on ltn's machine + optional `--self-contained true` build for universal GitHub Release (`GVAKey-v1.0.0-win-x64.exe` running on any Windows 10/11 PC without installing .NET!).

---

## 6. Left to the Builder (Implementation Discretion)
- Exact P/Invoke struct marshaling and `SendInput` timing tuning for Chromium address bars vs Notepad/Word.
- Exact WPF custom control templates (keycap bevel, recessed LED indicator, slider styling) as long as they adhere strictly to the Section 4 tokens and `/unslop` checklist.
- Curation and JSON schema details of the offline 968-noun German dictionary (`der/die/das`, plural, VI/EN meanings, examples) and the 568-word English restore list.
- Exact `xUnit` test case matrix covering German diphthongs, undo sequences, capitalization, and Vietnamese tone placement.
