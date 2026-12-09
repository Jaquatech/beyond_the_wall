---
name: btw-rig-vfx-and-rifts
description: >-
  Project-specific invariants and workflows for Beyond the Wall's Quaternius
  hero rig/armor mounts, Hunyuan3D GLB trimming, native Forward+ elemental VFX
  shaders and particles, and Challenge Rift terrain/enemy navigation. Use when
  editing hero gear visuals, QuaterniusHeroAnimator, PlayerVisualBuilder,
  ElementalVfxShaders, CombatVfxFactory, ChallengeDungeonArena3D, or EnemyAgent3D.
---

# Beyond the Wall — Hero Rig, Native VFX & Challenge Rift Guide

## 1. Quaternius Hero Rig & Hunyuan3D Armor GLBs
Reference files: `src/Scripts/Gameplay/Player/QuaterniusHeroAnimator.cs`, `src/Scripts/Gameplay/Player/PlayerVisualBuilder.cs`, `scripts/import_run18_gear.py`.

- **Chest Armor & Cape Anchor (`DEF-spine.002`):** Always mount chestplates, mantles, and `_capePivot` to `DEF-spine.002` (stays upright `-0.4°` to `-1.8°`), **never** `DEF-spine.003` (pitches forward `+10.7°` to `+28.8°` in `Idle_Loop`, `Spell_Simple_Idle_Loop`, and `Sword_Idle`, swinging rigid chest armor backward into the spine and exposing the front torso).
- **Waist Belt Anchor (`DEF-hips`):** `DEF-hips` sits at `Z = -0.050m` with `+7.5°..+8.9°` forward pitch in idle poses; compensate on `AttachWaistBelt` with forward offset (`Z ≈ +0.056` to `+0.062`) and negative X-pitch (`-6°` to `-8°`).
- **Off-Hand Bone Selection:** Attach Warrior shields to `DEF-forearm.L` and Sorcerer focuses (grimoires, orbs, totems) to `DEF-hand.L`.
- **Headgear & Capes:** Flat XY horseshoe crowns/circlets need ~`58°` forward X-pitch (`Scale` tuned per tier) to wrap as a brow circlet instead of standing vertically like a halo. Place `_capePivot` behind back armor (`Z ≈ -0.21..-0.23`) and assign a clean matte woven `StandardMaterial3D` rather than inheriting mossy stone/bark textures.
- **Animation Speed Gotcha:** Never combine `AnimationPlayer.Play(..., customSpeed)` with a non-1.0 `AnimationPlayer.SpeedScale` — Godot multiplies them together and squares the speed change.
- **Hunyuan3D GLB Trimming:** Inspect binary glTF vertex cross-sections with stdlib Python (`json`/`struct` — no `PIL` required) to strip baked white mannequin torsos/limbs before running Godot `--headless --import`.

## 2. Native Forward+ Elemental VFX & Procedural SFX
Reference files: `src/Scripts/Gameplay/Combat/ElementalVfxShaders.cs`, `src/Scripts/Gameplay/Combat/CombatVfxFactory.cs`, `src/Scripts/Core/Audio/NordicAudioService.cs`, `scripts/generate_elemental_sfx.py`.

- **Reuse Cached Forward+ Assets:** Prefer the cached 128×128 RGBA8 procedural sprites (`SoftGlowTex`, `SparkStreakTex`, `FlameWispTex`, `FrostCrystalTex`), `GradientTexture1D` ramps, `CurveTexture`s, and shaders (`LightningPlasmaShader`, `VolumetricFireShader`, `CrystallineFrostShader`) in `ElementalVfxShaders.cs` — zero external plugin bloat and 100% `.pck`-safe.
- **Godot 4.7 C# `ParticleProcessMaterial` API:** Assign `ColorRamp` and `ScaleCurve` directly. For velocity-aligned spark streaks, set `ParticleFlagAlignY = true` paired with `BaseMaterial3D.BillboardModeEnum.Particles` on a `QuadMesh`.
- **Broadband Elemental SFX Pipeline:** Synthesize 44.1 kHz 16-bit stereo WAVs with zero-phase FFT spectral noise shaping (`scripts/generate_elemental_sfx.py` via Python 3.14 + `numpy`, never tonal buzzers), register multi-variant arrays in `NordicAudioService._clipVariations`, run Godot `--headless --import`, and audibly verify every WAV with `read_file`.

## 3. Challenge Rift Terrain & Enemy Tree Avoidance
Reference files: `src/Scripts/Gameplay/World/ChallengeDungeonArena3D.cs`, `src/Scripts/Gameplay/World/NordicPbrLibrary.cs`, `src/Scripts/Gameplay/Enemies/EnemyAgent3D.cs`.

- **Smoke-Test Scope:** `.\scripts\dev.ps1 smoke-gpu` renders only the main Lapland overworld, **not** an instanced Challenge Rift — flag Rift shader/terrain/spawn edits as requiring an in-game Rift playtest for GPU visual verification.
- **Triplanar Rift Terrain & Slope Filters:** `NordicPbrLibrary.CreateDungeonTerrainMaterial` drives a 4-layer world-space triplanar PBR shader (reading the corridor path mask from vertex `COLOR.a` and perturbing normals in world space without tangents). Keep Rift tree placement slopes tight (`normal.Y >= 0.64f` valley, `>= 0.68f` ridge) so trunks do not overhang cliff walls.
- **Trunk-Shaking Fix (`EnemyAgent3D.cs`):** Layer-1 raycast idle patrol candidate offsets and immediately abandon blocked patrol legs. In `UpdateObstacleAvoidanceAndUnstuck`, commit to a single tangent sign on fresh contact (`prevStuck < 0.25f`) rather than re-evaluating left/right every physics frame, keeping minimum avoidance speed down to `0.25f` with horizontal `GetSlideCollisionCount()` normal checks as fallback.
