# Beyond the Wall — Session Handoff

## Project & Environment
- **Engine & Tech:** Godot 4.7.2 .NET (`Forward+`), C#, Jolt Physics, `Terrain3D`
- **Repo Root:** `C:\Tools\beyond_the_wall` (`src\` is the Godot project)
- **OS / Shell:** Windows, PowerShell 5.1 (use `;` instead of `&&` / `||`)
- **D&D 5e Reference Library:** `C:\DevTools\beyond_the_wall\d_and_d_books_pdf\*.md` (all 44 PDFs pre-converted to `.md` via PyMuPDF — **never** read the raw large PDFs directly)

## Completed Milestones
1. **3D Generated Assets (50 GLBs):** All Run 1–5 GLBs integrated in `src\Assets\Models\Generated\` and `src\Scripts\Gameplay\World\GeneratedAssetLibrary.cs`, wired across Rovakylä, Strongholds, Caches, Cairns, Challenge Rifts, the 6 Monster Manual enemies, and the 3 Lapland frontier beasts (`RabidTimberWolf`, `KontioBear`, `AhmaWolverine`) in `EnemyAgent3D.cs`.
2. **D&D *Monster Manual* Enemies (6 Archetypes):** `IceMephit`, `WinterWolf`, `Owlbear`, `Banshee`, `FrostTroll`, and `FrostGiant` wired into `EnemyAgent3D.cs`, `SquadTacticsService.cs`, `ChallengeDungeonService.cs`, `CursedCairnEvent3D.cs`, and `LaplandWorldBuilder.cs`.
3. **Weekly Colab Pipeline & Master Queue (`Run_03`–`Run_17`):** Located in `research\colab_h100_asset_tests\weekly_colab_runs\` (`INDEX.md`), including unified A100/H100-ready `Run_Master_Queue_06_to_17.ipynb` with Colab Secrets `HF_TOKEN`, adaptive VRAM scaling, and resume-safe per-asset Drive sync.
4. **Music & Studio Pipeline (`beyond-macmini`):**
   - M4 Mac Mini (`ssh beyond-macmini`, `~/btw_studio`) provisioned with `ffmpeg 9.1`, **ACE-Step 1.5 (Apache 2.0, Apple Silicon MLX)**, and `.venv-2d` (`mflux`).
   - 4 original 62s Nordic dark-fantasy `.mp3` tracks (`music_prologue_theme.mp3`, `music_rovakyla_town.mp3`, `music_lapland_wilds.mp3`, `music_boss_crucible.mp3`) in `src\Assets\Audio\Music\`, wired into `StoryScreenOverlay.cs` and dynamic Town/Wilds/Boss crossfading in `NordicAudioService.cs`.
   - Windows release & Inno Setup 6 installer helpers wired in `scripts\dev.ps1` (`export-win`, `installer-win`) with `installer\BeyondTheWall.iss` (user-selectable install folder).
5. **Opening Prologue Cinematics & Narration:**
   - All 4 scenes / 6 clips (`prologue_s0.ogv` at `0.68x` = `11.52s`, `prologue_s0_b1.ogv`, `prologue_s1_b0.ogv`, `prologue_s1_b1.ogv`, `prologue_s2.ogv`, `prologue_s3.ogv`) live in `src\Assets\Cinematics\` (raw `.mp4` sources in `src\Assets\Cinematics\raw\`).
   - `StoryScreenOverlay.cs` supports per-beat `.ogv` resolution, play-once with final-frame hold & slow drift (`1.00x -> 1.04x`), smooth crossfade to next beat, and `StoryMusicPlayer`.
   - All **48 story narration MP3s** regenerated in `src\Assets\Audio\Narration\` using `en-US-ChristopherNeural` (`-3Hz`) via `scripts\generate_story_narration.py`.
6. **World, Pathways, Distance Detail & *Usva* Mist:**
   - `LaplandWorldBuilder.cs`: Snowy Rovakylä village yards, batched `MultiMeshInstance3D` granite flagstone & timber-plank walkways, Depth-based atmospheric fog (`FogDepthBegin=34m`, `FogDepthEnd~203m`), 6 drifting `FogVolume` *usva* basins, and `[Esc]` controls in `SystemPausePanel.cs` for **Distance Detail (LOD)** presets & **Lapland Usva** slider.
7. **Bug Fixes Verified:**
   - Removed duplicate Ice Mephit Death Burst inside `_PhysicsProcess` (fixed 8 FPS drop & 60 Hz noise spam).
   - Softened & rate-limited spawn/portal/horn/frost SFX in `NordicAudioService.cs`.
   - Fixed `QuestNpc3D.cs` so only `_bodyRig` rotates toward the player (lantern posts stay bolted in place for all NPCs) and aligned `EmbeddedAxe` on Ilmari's chopping block.
   - Fixed Challenge Rift boss walkability, 2.5x density, mob-level drop rolling, Rift retreat option, and reload spawn safety.
8. **Cloth Physics Decision (`feat/cloth-movement-test`, unmerged benchmark):**
   - Selected **`SpringBoneSimulator3D`** (over `SoftBody3D`) for Lapland character cloaks and heavy winter fur coats (`0.00 cm` clipping, `1.00x` bone lengths, `1`-frame teleport recovery, no Jolt 20-FPS jitter).
   - Required Godot 4.7.2 settings for rigged characters: `Skeleton3D.ModifierCallbackModeProcess = Physics`, explicit `MeshInstance3D.Skeleton = mesh.GetPathTo(skeleton)`, curved 5×5 cloak chains with progressive stiffness (`4.0 → 0.85`), heavy drag (`0.68 → 0.45`), strong downward gravity (`2.6 → 2.3`), `ExternalForce` scaled relative to gravity (`~10–35%`), `SpringBoneCollisionCapsule3D` body capsules (`Chest`, `Pelvis`, `ThighL/R`, `UpperArmL/R`), and `.Reset()` on teleports.

## Next Up Queue
1. **Integrate Colab `Run_06`–`Run_17` Assets:** Wire completed runs (`Run_06`–`Run_10` already ready locally, `Run_11`–`Run_17` finishing on A100) into `GeneratedAssetLibrary.cs`, `EnemyAgent3D.cs`, `QuestNpc3D.cs`, and `LaplandWorldBuilder.cs`.
2. **Hunyuan3D-2.1 Full PBR Upgrade Pass (H100/A100):** Upgrade key close-up models (**Rovakylä NPCs -> Bosses -> fur/detailed monsters -> Players**) with `Hunyuan3D-2.1` native Albedo + Metallic + Roughness + Normal maps (`22k–30k` tris) and preserve PBR maps in `GeneratedAssetLibrary.cs` (plus optional offline Normal/Roughness synthesis for existing `v2.0` props).
3. **Hero Rigging, `SpringBoneSimulator3D` Coats & Visual/Movement Polish:** Rig A-pose Tietäjä/Soturi & town NPCs with `Skeleton3D` + `AnimationPlayer` + `SpringBoneSimulator3D` heavy winter fur cloaks, then playtest visuals and movement feel.
4. **Implement Remaining Pre-Registered D&D Archetypes & Optional Town FPS Optimization:** Wire `AbominableYeti`, `BarrowWight`, `Remorhaz`, `YoungWhiteDragon`, Wave 2 Undead/Blights/Fey, and Wave 3 beasts/lycanthropes/titans.

## Essential Commands
```powershell
Set-Location "C:\Tools\beyond_the_wall"
.\scripts\dev.ps1 build       # MSBuild check (require 0 warnings, 0 errors)
.\scripts\dev.ps1 test        # Headless C# self-test suite ([SELF-TEST PASS])
.\scripts\dev.ps1 smoke-gpu     # Vulkan Forward+ GPU smoke check ([SMOKE-GPU PASS])
.\scripts\dev.ps1 export-win    # Portable unsigned Windows x64 build in releases\win64\
.\scripts\dev.ps1 installer-win # Inno Setup installer -> installer\out\BeyondTheWall_Setup.exe
python .\scripts\convert_cinematics_to_ogv.py
python .\scripts\generate_story_narration.py --voice en-US-ChristopherNeural --pitch -3Hz
```
