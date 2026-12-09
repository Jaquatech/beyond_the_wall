# Beyond the Wall — Agent Workspace Guide

- **Godot Project:** `C:\Tools\beyond_the_wall\src` (Godot 4.7.2 .NET, Forward+, Jolt Physics, Terrain3D).
- **Session State & Next Tasks:** Read [`docs/SESSION_HANDOFF.md`](docs/SESSION_HANDOFF.md) first when picking up in a fresh conversation.
- **Shell:** Windows PowerShell 5.1 — never use `&&` or `||`; use `;` and check `$LASTEXITCODE`. Avoid nested double quotes inside `python -c` (use single quotes or a script file); local Python 3.14 has `numpy` but no `PIL`/Pillow.
- **Verification:** Always verify C# or world changes from `C:\Tools\beyond_the_wall` with:
  - `.\scripts\dev.ps1 build`
  - `.\scripts\dev.ps1 test`
  - `.\scripts\dev.ps1 smoke-gpu`
- **Native Godot 4.7 Forward+ First:** Prefer native `ShaderMaterial`, `GpuParticles3D` with procedural textures/ramps, and pure C# over third-party AssetLib plugins so VFX and gameplay systems remain lightweight and 100% `.pck`-safe.
- **Windows Installer Cadence:** Skip `.\scripts\dev.ps1 installer-win` and `export-win` during routine code/world iterations; only rebuild `BeyondTheWall_Setup.exe` when `installer/`, export configuration, or packaging behavior changes (or when explicitly asked).
- **Exported `.pck` Asset Loading:** Godot strips raw `.glb`, `.mp3`, `.wav`, `.ogv`, `.jpg`, and `.png` files from `.pck` and remaps them to imported resources. Always include `ResourceLoader.Exists(...)` / `ResourceLoader.Load<...>(...)` fallbacks alongside `Godot.FileAccess` (never rely on `System.IO.File.Exists(ProjectSettings.GlobalizePath("res://..."))` for packaged runtime checks or self-tests).
- **Audio QA Gate:** Synthesize SFX with broadband physical modeling / FFT spectral shaping (never tonal oscillator buzzers), and audibly inspect every generated or modified `.mp3` music or `.wav` SFX file via `read_file` before committing or wiring it.
- **Git Staging Hygiene:** Never run `git add -A` (Godot leaves untracked `.import`, `.uid`, and extracted `*_0.png` cache files in `src/`). Stage explicit intended paths and confirm `.glb` / `.wav` / `.mp3` binaries are tracked via Git LFS before committing.
- **D&D 5e Reference Books:** Read the pre-converted `.md` files in `C:\DevTools\beyond_the_wall\d_and_d_books_pdf\*.md` — **never** call `read_file` on the large raw `.pdf` files.
- **Cinematics & Narration Helpers:** `scripts\convert_cinematics_to_ogv.py` and `scripts\generate_story_narration.py`.
