# Beyond the Wall — Agent Workspace Guide

- **Godot Project:** `C:\Tools\beyond_the_wall\src` (Godot 4.7.2 .NET, Forward+, Jolt Physics, Terrain3D).
- **Session State & Next Tasks:** Read [`docs/SESSION_HANDOFF.md`](docs/SESSION_HANDOFF.md) first when picking up in a fresh conversation.
- **Shell:** Windows PowerShell 5.1 — never use `&&` or `||`; use `;` and check `$LASTEXITCODE`.
- **Verification:** Always verify C# or world changes from `C:\Tools\beyond_the_wall` with:
  - `.\scripts\dev.ps1 build`
  - `.\scripts\dev.ps1 test`
  - `.\scripts\dev.ps1 smoke-gpu`
- **D&D 5e Reference Books:** Read the pre-converted `.md` files in `C:\DevTools\beyond_the_wall\d_and_d_books_pdf\*.md` — **never** call `read_file` on the large raw `.pdf` files.
- **Cinematics & Narration Helpers:** `scripts\convert_cinematics_to_ogv.py` and `scripts\generate_story_narration.py`.
