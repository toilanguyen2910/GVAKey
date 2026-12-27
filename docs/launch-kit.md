# GVAKey Launch Kit — Ready-to-Post Community Copy

Curated, plain-spoken posts tailored to each community's culture (zero hype words, clear problem/solution, real screenshots and demo GIF).

---

## 1. Reddit — `r/German` & `r/learngerman`

**Title:**
`I built a free open-source Windows tool to type ä/ö/ü/ß on a US keyboard without QWERTZ Y/Z swap (+ offline der/die/das lookup)`

**Body:**
```markdown
If you learn or write German on Windows with a US QWERTY keyboard, the built-in options are rough:
- Windows German keyboard flips Y and Z and moves `- / ; ' [ ]` everywhere.
- US-International turns `'` and `"` into dead keys.

I built **GVAKey**, a lightweight native Windows tray app (free, MIT open source, 100% offline, no telemetry) to fix this for daily use:

- **Smart Telex-DE (default):** `ae → ä`, `oe → ö`, `ue → ü`, `sz → ß` (`SZ → ẞ`). Automatically protects German diphthongs, hiatus exceptions, and Duden §25 `sz` boundaries (`neue`, `Feuer`, `bauen`, `Mauer`, `Pause`, `bequem`, `Quelle`, `aktuell`, `Poesie`, `Wasser`, `müssen`, `dass`, `Szene`, `Disziplin`) and lets you repeat the last key to undo (`aee → ae`).
- **US-Safe German Keymap:** `[ ; ' - → ü ö ä ß` while keeping `Y` and `Z` in US positions (hold `Right Alt` on those keys to type raw `-` for `E-Mail`/`U-Bahn` or quotes).
- **Global `Right Alt` shortcuts** (`RAlt + a/o/u/s/e/,/.`) work even when you switch back to English.
- **Offline `der / die / das` popup (`Ctrl + Alt + D`):** highlights a word in any app or lets you search 918 Goethe A1–B2 nouns offline (with plural, English & Vietnamese meanings, example sentences, and Windows TTS pronunciation).
- **Floating German character bar (`Ctrl + Alt + K`):** non-activating quick strip (`ä ö ü Ä Ö Ü ß ẞ € „ “ §`) + editable German email macros (`mfg`, `lg`, `zB`, `vdiv`).

It also includes a built-in Vietnamese Telex/VNI engine (`Ctrl + Shift` cycles `DE / VI / EN`, backed by 1,855 automated IME tests across DE, VI, and 566 curated English auto-restore words) so learners don't get hook conflicts with UniKey/EVKey.

Try Smart Telex-DE right in your browser: https://toilanguyen2910.github.io/GVAKey/  
Repo & downloads: https://github.com/toilanguyen2910/GVAKey  
Direct v1.1.4 release: https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.1.4

*(Note: because the `.exe` is unsigned indie software, Windows SmartScreen may show a blue prompt at first launch — full source code and SHA-256 checksums are included if you prefer to verify or build from source.)*

Feedback and missing A1–B2 noun requests are very welcome in GitHub Discussions.
```

---

## 2. Reddit — `r/windows`, `r/software`, `r/dotnet`

**Title (`r/dotnet`):**
`Showoff: GVAKey v1.1.4 — A 1.92 MB native .NET 10 WPF + Win32 WH_KEYBOARD_LL 3-in-1 keyboard utility (DE/VI/EN) with 1,855 IME tests & custom Braun-inspired UI`

**Title (`r/windows` / `r/software`):**
`I made GVAKey — a lightweight native Windows 3-in-1 keyboard utility (German / Vietnamese / English) on US QWERTY with offline der/die/das lookup`

**Body:**
```markdown
Built a small native Windows desktop utility in C# / .NET 10 WPF (`net10.0-windows`, zero Electron, zero external UI frameworks, zero telemetry) for people who switch frequently between German, English, and Vietnamese on US keyboards.

**Technical highlights:**
- Single Win32 `WH_KEYBOARD_LL` + `WH_MOUSE_LL` hook with `LLKHF_INJECTED` filtering and batched `SendInput(KEYEVENTF_UNICODE)` — eliminates dual-hook backspace bugs when typing in Chrome, Edge, Word, or Electron apps.
- Release-triggered `Ctrl + Shift` mode switching (automatically cancels if another key is pressed, so `Ctrl + Shift + T/C/Esc` never collide).
- Per-app exclusion monitor (`Code.exe`, `WindowsTerminal.exe`, `cmd.exe`, `powershell.exe`, `devenv.exe` auto-switch to `EN` and restore your mode on leave).
- Pure `GVAKey.Core` engine library covered by **1,855 automated IME xUnit tests** (`0` warnings/errors) — German Smart Telex-DE + Duden §25 `sz` guards, Vietnamese Telex/VNI parity with UniKey/EVKey, 566 curated English auto-restore words, macros, dictionary ranking, and atomic settings persistence.
- GPU-composited WPF motion (`KeySpline(0.23,1,0.32,1)`, `SnapshotAndReplace`, respects Windows `ClientAreaAnimation` reduced-motion) + built-in and custom wallpaper backdrop with live scrim/blur sliders.
- Ships as both a **1.92 MB** framework-dependent portable `.exe` and a standalone single-file `.exe`.

Live interactive browser demo: https://toilanguyen2910.github.io/GVAKey/  
GitHub: https://github.com/toilanguyen2910/GVAKey  
Release v1.1.4: https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.1.4

Would love code reviews on the Win32 hook / `SendInput` path or feature ideas for future releases.
```

---

## 3. Hacker News (`Show HN`)

**Title:**
`Show HN: GVAKey – Native Windows DE/VI/EN keyboard on US QWERTY + offline der/die/das`

**Text:**
```text
I built GVAKey (MIT, C# / .NET 10 WPF) because typing German umlauts on Windows with a US keyboard while also using a Vietnamese input engine (UniKey/EVKey) is surprisingly broken: Windows German swaps Y/Z (QWERTZ) and punctuation, US-International dead keys interfere with coding, and running two WH_KEYBOARD_LL hooks side by side corrupts backspaces in Chromium and Office.

GVAKey (v1.1.4) merges German, Vietnamese (Telex/VNI), and English into one low-level Win32 hook, backed by 1,855 automated IME tests:
- German Smart Telex (ae/oe/ue/sz -> ä/ö/ü/ß) with diphthong, hiatus, and Duden §25 sz guards (neue, Feuer, bauen, bequem, aktuell, Poesie, Wasser, müssen, Szene, Disziplin) and repeat-key undo; plus a US-Safe German keymap ([ ; ' - -> ü ö ä ß with Right Alt raw-US recovery).
- Vietnamese Telex/VNI parity with UniKey/EVKey (live backspace tone repositioning, 566 curated English auto-restore words).
- Offline Goethe A1–B2 der/die/das lookup popup (Ctrl+Alt+D, 918 nouns, ASCII fallback search, Windows SAPI TTS) and non-activating floating character bar (Ctrl+Alt+K, including §).
- Per-app auto-switch to EN in terminals/IDEs, atomic settings persistence, built-in SHA-256 verified GitHub release updater, zero telemetry, zero keystroke logging.

Portable single-file build is 1.92 MB (plus a standalone self-contained .exe on Releases). You can try Smart Telex-DE directly in your browser without downloading anything: https://toilanguyen2910.github.io/GVAKey/ — happy to answer questions on the Win32 hook edge cases or input state machines.

https://github.com/toilanguyen2910/GVAKey
```

---

## 4. Product Hunt

- **Name:** `GVAKey`
- **Tagline (57 chars):** `Native Windows DE / VI / EN keyboard + offline der/die/das`
- **Short Description:**
  `Type German (ä ö ü ß), Vietnamese (Telex/VNI), and English on a US QWERTY keyboard without QWERTZ Y/Z swaps or dual-hook bugs. Includes offline der/die/das lookup with pronunciation, editable macros, floating character bar, and Braun-inspired customizable wallpapers.`
- **Maker First Comment:**
  `Hi Product Hunt — I built GVAKey after getting frustrated switching between Windows' German QWERTZ layout and Vietnamese typing utilities. Everything lives in one lightweight native Windows .exe (v1.1.4, MIT open source, 100% offline, zero telemetry, 1,855 automated IME tests). You can try Smart Telex-DE directly in your browser at https://toilanguyen2910.github.io/GVAKey/ (ae/oe/ue/sz with automatic Duden §25 & diphthong protection for words like neue, Feuer, Szene, and Wasser), hit Ctrl+Alt+D to check der/die/das offline, and customize the studio wallpaper to match your desk. Feedback and next-release ideas are welcome on GitHub Discussions.`

---

## 5. Cộng đồng Việt Nam (Facebook Groups / Voz / Tinh tế / J2TEAM)

**Tiêu đề:**
`Mình tự code GVAKey — bộ gõ 3-trong-1 Đức / Việt / Anh miễn phí cho Windows (không đảo Y/Z, không xung đột UniKey, có tra nhanh der/die/das offline)`

**Nội dung:**
```markdown
Trước giờ gõ tiếng Đức trên Windows hay vướng 2 thứ:
1. Bật bàn phím German mặc định của Windows thì bị đổi sang QWERTZ (lộn Y/Z, loạn phím dấu câu).
2. Cài thêm tool gõ Đức chạy song song UniKey/EVKey thì hay lỗi nhảy chữ, mất backspace trên Chrome/Word/Zalo.

Mình vừa phát hành **GVAKey v1.1.4** (mã nguồn mở MIT, gõ & tra từ 100% offline, không log phím, không theo dõi, có nút tự cập nhật kiểm tra SHA-256, được kiểm chứng bởi **1.855 bài test bộ gõ tự động**) gom cả **Đức – Việt – Anh** vào đúng 1 file `.exe`:
- **Chuyển `DE / VI / EN` bằng `Ctrl + Shift`** (không cướp tổ hợp `Ctrl + Shift + T/C`).
- **Gõ tiếng Đức tự nhiên trên phím US:** mặc định Smart Telex-DE (`ae → ä`, `oe → ö`, `ue → ü`, `sz → ß`), tự bảo vệ từ thật & biên âm `sz` theo Duden §25 (`neue`, `Feuer`, `bauen`, `Wasser`, `müssen`, `dass`, `Szene`, `Disziplin`); có sẵn chế độ phím Đức `[ ; ' -` nhưng giữ nguyên `Y/Z` và phím tắt `Right Alt + a/o/u/s/e` dùng ở mọi chế độ.
- **Tích hợp sẵn Tiếng Việt Telex/VNI ngang ngửa UniKey/EVKey** (gồm `w → ư`, bỏ dấu kiểu mới/cũ kèm tự dời dấu khi bấm Backspace, tự khôi phục 566 từ tiếng Anh chọn lọc khi bấm Space) nên không cần mở kèm UniKey/EVKey.
- **Tiện ích học tiếng Đức offline:** bôi đen từ bấm `Ctrl + Alt + D` để tra nhanh giống `der / die / das`, số nhiều, nghĩa Việt–Anh và nghe phát âm (918 danh từ A1–B2); thêm bảng gõ tắt (`mfg`, `lg`, `zB`, `vdiv`) và thanh ký tự nổi `Ctrl + Alt + K` (gồm cả `§`).
- **Tùy biến hình nền app:** kèm 3 hình nền tối giản phong cách Braun hoặc chọn ảnh riêng từ máy, có thanh chỉnh độ tối/mờ để chữ luôn rõ.

Dùng thử ngay trên trình duyệt (không cần tải):
https://toilanguyen2910.github.io/GVAKey/

Link tải bản v1.1.4 chạy ngay (không cần cài gì) & mã nguồn mở:
https://github.com/toilanguyen2910/GVAKey/releases/tag/v1.1.4

*(Vì là app cá nhân mã nguồn mở chưa mua chứng chỉ ký số nên Windows SmartScreen có thể hiện bảng xanh ở lần chạy đầu — bấm More info → Run anyway, hoặc kiểm tra mã SHA-256 / tự build từ mã nguồn trong repo nhé. Mọi người dùng thử có góp ý từ vựng hay lỗi gì cứ mở mục Discussions trên GitHub giúp mình.)*
```

### Kịch bản quay TikTok / Reels / YouTube Shorts (30 giây)
- **0–4s (Hook):** Màn hình gõ nhầm chữ `z/y` trên bàn phím Đức Windows → text overlay: *"Học tiếng Đức trên Windows mà cứ bị lộn Y/Z với kẹt UniKey?"*
- **4–12s (Demo gõ):** Mở `GVAKey`, gõ trực tiếp `ueber → über`, `Strasze → Straße`, `neue Feuer bauen` (giữ nguyên không lỗi), bấm `Ctrl + Shift` (OSD trượt lên `VI · Telex`) gõ tiếp `tiếng Việt` mượt trong cùng 1 ô.
- **12–20s (Killer feature):** Bôi đen chữ `Straße`, bấm `Ctrl + Alt + D` → popup `die Straße · die Straßen — con đường, phố` trượt lên kèm bấm loa đọc phát âm; bấm `Ctrl + Alt + K` bật thanh ký tự nổi.
- **20–26s (Ngoại hình):** Vào tab **Hình nền**, click đổi `Braun Studio → Berlin Dusk → Typist Rain` (crossfade mượt) + kéo thanh scrim/blur.
- **26–30s (CTA):** Hiện banner `GVAKey v1.1.4` + *"Miễn phí 100% mã nguồn mở — dùng thử ngay trên trình duyệt tại toilanguyen2910.github.io/GVAKey hoặc tải trên GitHub (link ở bio/comment)"*.
