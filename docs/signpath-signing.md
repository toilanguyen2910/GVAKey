# SignPath Foundation — Kiểm tra điều kiện & Hướng dẫn tích hợp ký số cho GVAKey

Tài liệu này tổng hợp kết quả rà soát điều kiện đăng ký chương trình ký số miễn phí cho mã nguồn mở của **SignPath Foundation** (`https://signpath.org` / `https://signpath.io`), mẫu điền đơn sẵn cho GVAKey, và cấu hình tích hợp vào `.github/workflows/release.yml` sau khi được duyệt.

---

## 1. Bảng đối chiếu điều kiện SignPath Foundation cho `toilanguyen2910/GVAKey`

| Tiêu chí SignPath Foundation | Trạng thái GVAKey | Ghi chú / Hành động |
| :--- | :---: | :--- |
| **Giấy phép OSS được OSI công nhận (không dual-license thương mại)** | **Đạt** | MIT License thuần ([LICENSE](../LICENSE)), repo công khai 100%. |
| **Không chứa mã độc / adware / PUP / mã đóng** | **Đạt** | `GVAKey.Core` và `GVAKey.App` có **0 package NuGet bên thứ ba** (chỉ dùng Microsoft .NET 10 / Win32 API), CodeQL 0 cảnh báo. |
| **Đã phát hành bản thật đúng định dạng cần ký** | **Đạt** | Đã có các bản phát hành `v1.0.0` → `v1.3.5` xuất đúng 2 file `GVAKey-win-x64-portable.exe` và `GVAKey-win-x64-standalone.exe`. |
| **Build hoàn toàn từ CI công khai (GitHub Actions)** | **Đạt** | `.github/workflows/release.yml` đã tự động build, chạy 2.144 unit test, kiểm tra khớp tag/version và xuất artifact bằng `actions/upload-artifact@v4`. |
| **Trang tải & tài liệu chức năng rõ ràng** | **Đạt** | `README.md` song ngữ + trang landing `https://toilanguyen2910.github.io/GVAKey/` + `SECURITY.md`. |
| **Code Signing Policy & Privacy Policy công khai** | **Đã chuẩn bị** | [CODE_SIGNING_POLICY.md](../CODE_SIGNING_POLICY.md) và [PRIVACY.md](../PRIVACY.md) đã soạn sẵn. Cần push lên `main` trước khi nộp đơn. |
| **Bảo mật tài khoản maintainer (2FA/MFA)** | **Bạn tự kiểm tra** | Bắt buộc bật 2FA trên GitHub `@toilanguyen2910` (và trên tài khoản SignPath khi tạo). Nên bật thêm branch protection cho `main`. |
| **Độ phổ biến cộng đồng & tuổi dự án (điểm xét duyệt quan trọng)** | **Cần bồi thêm** | Repo mới tạo (`2026-12-26`), 1 star, 1 maintainer. SignPath Foundation thường ưu tiên dự án đã có người dùng thực tế / độ nhận diện nhất định (stars, lượt tải, WinGet, bài thảo luận cộng đồng), đặc biệt với app dùng `WH_KEYBOARD_LL`. |

### Khuyến nghị thời điểm nộp đơn
- **Có thể nộp ngay** sau khi push `CODE_SIGNING_POLICY.md` + `PRIVACY.md` lên `main`, nhưng khả năng cao SignPath sẽ phản hồi *"hãy nộp lại khi dự án có thêm người dùng / độ phổ biến cộng đồng"* vì repo còn quá mới (1 ngày tuổi, 1 star).
- **Cách tối ưu tỷ lệ đậu ngay lần đầu:**
  1. Push `CODE_SIGNING_POLICY.md` và `PRIVACY.md` lên `main`, bật 2FA GitHub.
  2. Chờ PR WinGet đầu tiên (`https://github.com/microsoft/winget-pkgs/pull/518243`, đã pass 10/10 check + CLA) được merge rồi đẩy tiếp bản `1.3.5`, đồng thời chia sẻ theo [launch-kit.md](launch-kit.md) để có lượt tải, stars và dẫn chứng cộng đồng thực tế (Reddit / GitHub Discussions / WinGet).
  3. Gửi đơn đăng ký tới **SignPath Foundation** kèm các dẫn chứng đó.

---

## 2. Bản nháp câu trả lời điền đơn SignPath Foundation

Trang đăng ký chương trình Open Source:
- Điều kiện chương trình: `https://signpath.org/about/`
- Đăng ký Open Source trên SignPath: `https://about.signpath.io/product/open-source`

Bạn có thể copy và điều chỉnh thông tin dưới đây khi điền biểu mẫu:

- **Project Name:** `GVAKey`
- **Project Website / Download Page:** `https://toilanguyen2910.github.io/GVAKey/`
- **Source Code Repository:** `https://github.com/toilanguyen2910/GVAKey`
- **License:** `MIT License` (`https://github.com/toilanguyen2910/GVAKey/blob/main/LICENSE`)
- **Code Signing Policy URL:** `https://github.com/toilanguyen2910/GVAKey/blob/main/CODE_SIGNING_POLICY.md`
- **Privacy Policy URL:** `https://github.com/toilanguyen2910/GVAKey/blob/main/PRIVACY.md`
- **Security Policy URL:** `https://github.com/toilanguyen2910/GVAKey/blob/main/SECURITY.md`
- **CI / Build System:** `GitHub Actions` (`https://github.com/toilanguyen2910/GVAKey/blob/main/.github/workflows/release.yml`)
- **Artifacts to Sign:**
  - `GVAKey-win-x64-portable.exe` (~2.5 MB framework-dependent .NET 10 WPF single-file executable)
  - `GVAKey-win-x64-standalone.exe` (~167 MB self-contained .NET 10 WPF single-file executable)
- **Short Project Description (for reviewers):**
  > GVAKey is a free, MIT-licensed native C# / .NET 10 WPF 3-in-1 keyboard utility (German, Vietnamese, English) for Windows 10/11 on US QWERTY keyboards, bundled with an offline 968-noun German `der/die/das` dictionary and Windows SAPI pronunciation. It uses a single `WH_KEYBOARD_LL` keyboard hook strictly in transient in-memory word buffers to transform German umlauts (`ae/oe/ue/sz`) and Vietnamese Telex/VNI keystrokes without QWERTZ Y/Z swaps or dual-hook conflicts. The app ships with zero third-party NuGet dependencies, zero telemetry, zero keystroke logging, an opt-out toggle for its GitHub Releases update checker, a bilingual English/Vietnamese auto-detecting interface, JSON macro pack import, 2,144 automated xUnit tests, and passing GitHub CodeQL analysis (`csharp` + `actions`).
- **Why Code Signing Matters:**
  > Because GVAKey is distributed as standalone Windows `.exe` binaries without a commercial Authenticode certificate, Windows Defender SmartScreen blocks first-time users with an "Unknown publisher" warning. Code signing through SignPath Foundation directly from our public GitHub Actions release pipeline lets users verify authentic builds while maintaining full open-source build transparency.

---

## 3. Cấu hình SignPath & tích hợp vào `.github/workflows/release.yml` (sau khi được duyệt)

> **Lưu ý quan trọng về thứ tự ký và `SHA256SUMS.txt`:**  
> Ký Authenticode sẽ nhúng chữ ký vào file PE `.exe`, làm **thay đổi mã SHA-256** của file. Vì vậy `SHA256SUMS.txt` và bảng checksum trong Release Notes **bắt buộc phải được tính SAU bước ký SignPath**, không phải trước khi ký.

### Bước A — Thiết lập trên SignPath & GitHub
1. Cài **SignPath GitHub App** vào repo `toilanguyen2910/GVAKey` để SignPath xác thực nguồn gốc artifact từ GitHub Actions.
2. Trong bảng điều khiển **SignPath.io**:
   - Tạo Project slug: `gvakey`
   - Tạo **Artifact Configuration** cho gói `.zip` do `actions/upload-artifact@v4` tạo (chứa 2 file PE `GVAKey-win-x64-portable.exe` và `GVAKey-win-x64-standalone.exe`).
   - Tạo **Signing Policy** slug: `release-signing` (gắn với certificate do SignPath Foundation cấp; thiết lập approver là `@toilanguyen2910`).
3. Trong GitHub Repo **Settings → Secrets and variables → Actions**:
   - **Secret:** `SIGNPATH_API_TOKEN` (API token từ tài khoản SignPath của bạn)
   - **Variables:**
     - `SIGNPATH_ORGANIZATION_ID` = `<Organization ID từ SignPath>`
     - `SIGNPATH_PROJECT_SLUG` = `gvakey`
     - `SIGNPATH_SIGNING_POLICY_SLUG` = `release-signing`

### Bước B — Thay thế `.github/workflows/release.yml` bằng bản có bước ký SignPath

```yaml
name: Release

on:
  push:
    tags:
      - 'v[0-9]*.[0-9]*.[0-9]*'
  workflow_dispatch:

permissions:
  contents: read

concurrency:
  group: release-${{ github.ref }}
  cancel-in-progress: false

jobs:
  build:
    name: Build, test & package unsigned (win-x64)
    runs-on: windows-latest
    permissions:
      contents: read
    outputs:
      unsigned-artifact-id: ${{ steps.upload-unsigned.outputs.artifact-id }}

    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Verify tag matches project version
        if: startsWith(github.ref, 'refs/tags/v')
        shell: pwsh
        env:
          TAG_NAME: ${{ github.ref_name }}
        run: |
          $ErrorActionPreference = 'Stop'
          if ($env:TAG_NAME -notmatch '^v(\d+\.\d+\.\d+)(?:-[0-9A-Za-z.-]+)?$') {
            throw "Tag '$($env:TAG_NAME)' must follow semantic versioning like v1.3.0."
          }
          $tagBase = $Matches[1]
          [xml]$csproj = Get-Content 'src/GVAKey.App/GVAKey.App.csproj'
          $csprojVer = ($csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
          if ($csprojVer -ne $tagBase) {
            throw "Version mismatch: tag is '$($env:TAG_NAME)' but csproj has <Version>$csprojVer</Version>."
          }
          [xml]$manifest = Get-Content 'src/GVAKey.App/app.manifest'
          $manifestVer = $manifest.assembly.assemblyIdentity.version
          if ($manifestVer -ne "$tagBase.0") {
            throw "Version mismatch: tag is '$($env:TAG_NAME)' but app.manifest has version='$manifestVer'."
          }

      - name: Setup .NET 10 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'

      - name: Restore, build & run unit tests
        run: |
          dotnet restore GVAKey.sln
          dotnet build GVAKey.sln -c Release --no-restore --nologo
          dotnet test tests/GVAKey.Core.Tests/GVAKey.Core.Tests.csproj -c Release --no-build --nologo --verbosity minimal

      - name: Publish portable & standalone single-file binaries
        shell: pwsh
        run: |
          $ErrorActionPreference = 'Stop'
          New-Item -ItemType Directory -Path artifacts/unsigned -Force | Out-Null

          dotnet publish src/GVAKey.App/GVAKey.App.csproj -c Release -r win-x64 `
            --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
            -o artifacts/portable --nologo
          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
          Copy-Item artifacts/portable/GVAKey.exe artifacts/unsigned/GVAKey-win-x64-portable.exe -Force

          dotnet publish src/GVAKey.App/GVAKey.App.csproj -c Release -r win-x64 `
            --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
            -o artifacts/standalone --nologo
          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
          Copy-Item artifacts/standalone/GVAKey.exe artifacts/unsigned/GVAKey-win-x64-standalone.exe -Force

      - name: Upload unsigned artifact for SignPath
        id: upload-unsigned
        uses: actions/upload-artifact@v4
        with:
          name: GVAKey-win-x64-unsigned
          retention-days: 7
          path: |
            artifacts/unsigned/GVAKey-win-x64-portable.exe
            artifacts/unsigned/GVAKey-win-x64-standalone.exe

  sign-and-release:
    name: Sign via SignPath & Publish GitHub Release
    needs: build
    if: startsWith(github.ref, 'refs/tags/v') && !contains(github.ref_name, '-')
    runs-on: ubuntu-latest
    permissions:
      contents: write

    steps:
      - name: Submit signing request to SignPath
        uses: signpath/github-action-submit-signing-request@v3
        with:
          api-token: ${{ secrets.SIGNPATH_API_TOKEN }}
          organization-id: ${{ vars.SIGNPATH_ORGANIZATION_ID }}
          project-slug: ${{ vars.SIGNPATH_PROJECT_SLUG }}
          signing-policy-slug: ${{ vars.SIGNPATH_SIGNING_POLICY_SLUG }}
          github-artifact-id: ${{ needs.build.outputs.unsigned-artifact-id }}
          wait-for-completion: true
          output-artifact-directory: signed

      - name: Generate SHA256SUMS.txt and release notes from signed binaries
        shell: bash
        env:
          GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}
          REPO: ${{ github.repository }}
          TAG_NAME: ${{ github.ref_name }}
        run: |
          set -euo pipefail
          cd signed
          PORT_HASH=$(sha256sum GVAKey-win-x64-portable.exe | awk '{print toupper($1)}')
          STAND_HASH=$(sha256sum GVAKey-win-x64-standalone.exe | awk '{print toupper($1)}')
          PORT_LOWER=$(printf '%s' "${PORT_HASH}" | tr 'A-F' 'a-f')
          STAND_LOWER=$(printf '%s' "${STAND_HASH}" | tr 'A-F' 'a-f')

          printf '%s  GVAKey-win-x64-portable.exe\n%s  GVAKey-win-x64-standalone.exe\n' \
            "${PORT_HASH}" "${STAND_HASH}" > SHA256SUMS.txt
          sha256sum -c SHA256SUMS.txt

          GENERATED_NOTES=$(gh api "repos/${REPO}/releases/generate-notes" -f tag_name="${TAG_NAME}" --jq .body || true)
          {
            printf '# GVAKey %s\n\n' "${TAG_NAME}"
            if [ -n "${GENERATED_NOTES}" ]; then
              printf '%s\n\n' "${GENERATED_NOTES}"
            fi
            cat <<EOF
          ## Code Signing
          Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/). See [CODE_SIGNING_POLICY.md](https://github.com/${REPO}/blob/main/CODE_SIGNING_POLICY.md).

          ## SHA-256 Checksums & VirusTotal Verification

          | File | SHA-256 | VirusTotal |
          | :--- | :--- | :--- |
          | \`GVAKey-win-x64-portable.exe\` | \`${PORT_HASH}\` | [Inspect hash on VirusTotal](https://www.virustotal.com/gui/file/${PORT_LOWER}) |
          | \`GVAKey-win-x64-standalone.exe\` | \`${STAND_HASH}\` | [Inspect hash on VirusTotal](https://www.virustotal.com/gui/file/${STAND_LOWER}) |
          EOF
          } > ../final-notes.md

      - name: Publish GitHub Release
        shell: bash
        env:
          GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}
          REPO: ${{ github.repository }}
          TAG_NAME: ${{ github.ref_name }}
        run: |
          set -euo pipefail
          gh release create "${TAG_NAME}" \
            signed/GVAKey-win-x64-portable.exe \
            signed/GVAKey-win-x64-standalone.exe \
            signed/SHA256SUMS.txt \
            --repo "${REPO}" \
            --title "GVAKey ${TAG_NAME}" \
            --notes-file final-notes.md \
            --verify-tag \
            --latest
```

### Bước C — Checklist sau khi được SignPath Foundation duyệt
1. Cập nhật trạng thái trong [CODE_SIGNING_POLICY.md](../CODE_SIGNING_POLICY.md) sang *Active*.
2. Thêm câu ghi nhận bắt buộc vào [README.md](../README.md) (mục Download / Credits):  
   `Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).`
3. Cập nhật mục SmartScreen trên `README.md` và `docs/index.html` (chuyển từ *"unsigned executable"* sang *"signed by SignPath Foundation"*).
4. Sau lần phát hành đầu tiên có ký số, tải file `.exe` từ GitHub Releases về kiểm tra cục bộ bằng PowerShell:
   ```powershell
   Get-AuthenticodeSignature .\GVAKey-win-x64-portable.exe | Format-List Status, SignerCertificate
   ```
   Xác nhận `Status : Valid` và `Subject` chứa `SignPath Foundation`.
