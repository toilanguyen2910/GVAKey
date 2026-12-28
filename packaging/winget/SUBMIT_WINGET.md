# Submitting GVAKey to Windows Package Manager (`winget`)

The manifest files under `manifests/t/toilanguyen2910/GVAKey/1.3.0/` follow Microsoft's official `1.6.0` schema and point directly to the GitHub Release `v1.3.0` standalone x64 binary (`SHA256` verified). Historical `1.0.0`, `1.1.0`, `1.1.1`, `1.1.2`, `1.1.3`, `1.1.4` and `1.3.0` manifests remain preserved alongside `1.3.0`.

## 1. Validate locally

```powershell
winget validate --manifest "packaging/winget/manifests/t/toilanguyen2910/GVAKey/1.3.0"
```

Expected output: `Manifest validation succeeded.`

## 2. Test local portable install (optional)

```powershell
winget settings --enable LocalManifestFiles
winget install --manifest "packaging/winget/manifests/t/toilanguyen2910/GVAKey/1.3.0"
```

## 3. Submit PR to `microsoft/winget-pkgs`

### Option A — Automated via `wingetcreate` (fastest)
```powershell
winget install Microsoft.WingetCreate
wingetcreate submit --token <YOUR_GITHUB_PAT> "packaging/winget/manifests/t/toilanguyen2910/GVAKey/1.3.0"
```

### Option B — Standard GitHub Fork & PR
1. Fork `https://github.com/microsoft/winget-pkgs` on GitHub.
2. Copy the folder `packaging/winget/manifests/t/toilanguyen2910/` into your fork's `manifests/t/toilanguyen2910/`.
3. Commit on a branch (e.g., `new-package-gvakey-1.3.0`) and open a Pull Request against `microsoft/winget-pkgs:master`.
4. Once Microsoft's automated validation pipeline merges the PR, anyone on Windows 10/11 can install GVAKey with:
   ```powershell
   winget install toilanguyen2910.GVAKey
   ```
   (or simply `winget install gvakey`).
