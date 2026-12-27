# Code Signing Policy

**Project:** GVAKey (`https://github.com/toilanguyen2910/GVAKey`)  
**License:** MIT License ([LICENSE](LICENSE))  
**Status:** Prepared for SignPath Foundation Open Source Code Signing application *(current releases prior to approval remain unsigned and are verified via published `SHA256SUMS.txt`)*.

> *Post-approval notice placeholder:* Once approved by SignPath Foundation, official Windows releases will carry the attribution: **"Free code signing provided by SignPath.io, certificate by SignPath Foundation"**, and Windows will display **SignPath Foundation** as the verified publisher.

---

## 1. Scope of Signed Artifacts
Only official release executables built directly from tagged commits in the public `toilanguyen2910/GVAKey` repository via GitHub Actions (`.github/workflows/release.yml`) are eligible for code signing:
- `GVAKey-win-x64-portable.exe` (framework-dependent single-file `.NET 10` WPF executable)
- `GVAKey-win-x64-standalone.exe` (self-contained single-file `.NET 10` WPF executable)

### Explicit Exclusions
- Local developer builds, uncommitted working-tree builds, and pull-request artifacts are **never** signed with a production release certificate.
- No third-party binaries or bundled external utilities are included or submitted for signing (`GVAKey.Core` and `GVAKey.App` have zero third-party NuGet dependencies).
- Pre-release tags (e.g., `vX.Y.Z-rc.1`) are excluded from production release signing unless explicitly configured under a separate test/prerelease signing policy.

---

## 2. Build Integrity & Provenance
- Every release binary is compiled, unit-tested (`GVAKey.Core.Tests`), and packaged exclusively inside public, auditable GitHub Actions runners (`windows-latest`) triggered by annotated version tags (`vX.Y.Z`).
- The release workflow verifies that the Git tag matches both `src/GVAKey.App/GVAKey.App.csproj` (`<Version>`) and `src/GVAKey.App/app.manifest` before building.
- No signing private keys are ever stored on developer machines or in repository secrets; all signing keys reside inside SignPath's Hardware Security Module (HSM) and verify build provenance directly against the GitHub Actions workflow artifact ID.
- `SHA256SUMS.txt` is computed from the final release binaries and verified prior to publishing on GitHub Releases.

---

## 3. Team Roles & Security Controls

| Role | GitHub Account | Responsibilities |
| :--- | :--- | :--- |
| **Committer / Maintainer** | `@toilanguyen2910` | Authoring code, managing releases, and maintaining repository security |
| **Reviewer** | `@toilanguyen2910` | Reviewing all changes and automated CI / CodeQL checks before tagging |
| **Signing Approver** | `@toilanguyen2910` | Approving release signing requests in SignPath |

- Multi-Factor Authentication (MFA / 2FA) is mandatory for all Committers, Reviewers, and Signing Approvers on both GitHub and SignPath.io.
- Continuous static security analysis via GitHub **CodeQL** (`csharp` and `actions`) and the automated xUnit suite run on every push to `main`.
- Any suspected compromise of maintainer credentials, CI pipelines, or a signed binary will be reported immediately to SignPath Foundation for certificate revocation and disclosed via [GitHub Security Advisories](https://github.com/toilanguyen2910/GVAKey/security/advisories/new).

---

## 4. Privacy Policy
GVAKey does not collect telemetry, analytics, or keystroke logs. Full details on local data processing, the toggleable GitHub Releases update check, and CI signing metadata are documented in [PRIVACY.md](PRIVACY.md).

## 5. Security & Vulnerability Reporting
See [SECURITY.md](SECURITY.md) for supported versions, keyboard-hook scope transparency, and responsible vulnerability disclosure instructions.
