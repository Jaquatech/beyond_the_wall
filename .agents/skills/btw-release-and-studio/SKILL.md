---
name: btw-release-and-studio
description: >-
  Multi-step runbook for building and verifying Beyond the Wall's Windows Inno Setup
  installer (PCK checks, BOM-free presets, exported EXE verification) and running audio,
  music, or 3D generation workflows on kyoko (beyond-macmini) and Colab. Use when
  modifying installer/, packaging assets, verifying BeyondTheWall.exe, or generating
  music/SFX/3D assets.
---

# Beyond the Wall — Release Packaging & Studio Pipelines

## 1. Windows Export & Installer Build (Inno Setup 6)
Only run installer builds when `installer/`, export settings, or `.pck` asset packaging logic changes (or when explicitly asked).

1. Run standard workspace verification first:
   - `.\scripts\dev.ps1 build`
   - `.\scripts\dev.ps1 test`
   - `.\scripts\dev.ps1 smoke-gpu`
2. Build release + setup executable:
   - `.\scripts\dev.ps1 installer-win` -> outputs `releases\win64\` and `installer\out\BeyondTheWall_Setup.exe`.
   - Note: `src\export_presets.cfg` must be written UTF-8 **without BOM** (`[System.Text.UTF8Encoding]::new($false)`), otherwise Godot detects 0 export presets.
   - Do not re-add interactive/PowerShell `Invoke-WebRequest` downloads for >1 GB `.tpz` files; `scripts/dev.ps1` uses `curl.exe -fL --retry 3` + Zip integrity checks.
3. Verify the packed `.pck` binary directly (Windows GUI subsystems detach stdout unless redirected):
   ```powershell
   $out = "research\toolchain\downloads\exported_selftest_out.log"
   $err = "research\toolchain\downloads\exported_selftest_err.log"
   $p = Start-Process -FilePath ".\releases\win64\BeyondTheWall.exe" `
     -ArgumentList "--headless","--self-test" `
     -WorkingDirectory ".\releases\win64" `
     -RedirectStandardOutput $out -RedirectStandardError $err -NoNewWindow -Wait -PassThru
   if ($p.ExitCode -ne 0) { Get-Content $out, $err; exit $p.ExitCode }
   ```
   Repeat with `-ArgumentList "--smoke-gpu"` on GPU before distributing a changed installer.

## 2. Remote Mac Mini Studio (`ssh -o BatchMode=yes beyond-macmini`, host `kyoko`)
- **Workspace root:** `~/btw_studio` (tools: `/opt/homebrew/bin/ffmpeg`, `~/btw_studio/ACE-Step-1.5/.venv/bin/python` with Apache 2.0 MLX + `numpy`/`scipy`, `~/btw_studio/.venv-2d` with `mflux`).
- **Upload scripts via `scp`** rather than piping `base64 -d | bash` (commands like `brew` consume stdin and truncate remaining lines).
- **PowerShell -> SSH quoting:** Put remote `PATH=/opt/homebrew/bin:$PATH` inside **single quotes** (`ssh beyond-macmini 'export PATH=/opt/homebrew/bin:$PATH; ...'`) so PowerShell 5.1 does not expand `$PATH` or `$PY` locally.
- **Commercial License & Quality:** Use **ACE-Step 1.5** (Apache 2.0) for music and physical-modeling DSP (`scipy` + `ffmpeg`) for SFX — avoid non-commercial MusicGen/TangoFlux checkpoints. Listen to every generated clip via `read_file` before committing.
- **Local Windows Elemental SFX:** For broadband combat/elemental WAVs without SSHing to `kyoko`, run local Python 3.14 + `numpy` (`scripts/generate_elemental_sfx.py`) using zero-phase FFT spectral noise shaping (zero tonal buzzers), run Godot `--headless --import`, register multi-variant clips in `NordicAudioService._clipVariations`, and verify every WAV via `read_file`.

## 3. Colab 3D Generation Notebooks (`research/colab_h100_asset_tests/weekly_colab_runs/`)
- Never hardcode HuggingFace tokens (`hf_...`); read `userdata.get("HF_TOKEN")` cleanly.
- For **Hunyuan3D-2.1** (`hy3dshape` + `hy3dpaint` full PBR), sharpen **only** `baseColorTexture` albedo images and leave `normalTexture` / `metallicRoughnessTexture` channels untouched.
