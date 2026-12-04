# Beyond the Wall — Technical Architecture, Delivery & Roadmap

## 1. Target Hardware & Engine Selection
- **Target Platform**: Windows 10/11 x64, DirectX 12 / Vulkan 1.3, optimized for **NVIDIA RTX GPUs** (e.g., RTX 4070 targeting **90–144+ FPS** at 1440p).

### Recommended Engine: **Godot 4.4+ (.NET 8 / C#) — Vulkan Forward+**
Why Godot 4 (.NET) is the strongest choice for an AI-built realistic 3D ARPG over Unreal Engine 5, Unity, or a raw C++ renderer:
1. **100% Text-Based Project Files**: Every scene (`.tscn`), material/item resource (`.tres`), Material Maker graph (`.ptex`), shader (`.gdshader`), and script (`.cs`) is plain human-and-AI-readable text. AI worker models can generate, refactor, diff, and git-commit entire 3D zones, UI screens, and prefabs without touching binary `.uasset` files.
2. **Fast Compile & Headless Verification**: You already have `.NET` installed on this machine. Workers run `dotnet build` in ~2 seconds to catch type/compile errors immediately before you ever launch the game.
3. **Realistic PBR Graphics on Vulkan Forward+**:
   - Using **Vulkan Forward+**, **PBR 4K normal/roughness/metallic textures**, **SDFGI** (real-time global illumination), **Volumetric Fog**, **SSAO/SSR**, **TAA / FSR 2**, and physically-based sky/aurora shaders achieves a cold, gritty *PoE2 / Nordic* aesthetic at high frame rates.
4. **AAA Open-Source C++ Tech Stack Already Built-In or Plug-and-Play**:

| Library / Tool | Role in *Beyond the Wall* | Integration Status in Godot 4.4+ |
| :--- | :--- | :--- |
| **Jolt Physics** (`jrouwe/joltphysics`) | High-speed 3D rigidbodies, character/terrain collisions, ragdolls, projectiles | **Built into Godot Core** (native 3D physics engine) |
| **Recast Navigation** (`recastnavigation`) | Multi-threaded 3D navmesh baking & mob crowd pathfinding | **Built into Godot Core** (`NavigationServer3D`) |
| **meshoptimizer** (`zeux/meshoptimizer`) | Automatic vertex-cache optimization & mesh LOD generation on import | **Built into Godot Core** (3D asset import pipeline) |
| **Terrain3D** (`TokisanGames/Terrain3D`) | Clipmap open-zone Lapland terrain, 32 PBR height-blended textures, GPU grass/foliage, dynamic Jolt collision | **Adopt (C++ GDExtension)** |
| **FastNoise (Auburn)** | Procedural noise to stamp Finnish fells, valleys, and PBR textures into `Terrain3D` | **Built into Godot 4.7 Core** (`FastNoiseLite` C++ module; avoids stale 2024 alpha GDExtension ABI mismatch) |
| **Material Maker** (`RodZill4/material-maker`) | Procedural Substance-style PBR textures (snow, granite, bog-iron, bark); `.ptex` graphs are plain JSON! | **Adopt (Companion tool + Godot `.tres`/PBR export)** |
| **Effekseer** (`EffekseerForGodot4`) | Complex ARPG spell & boss VFX (*Chain Lightning* arcs, *Hammer of the Ancients* shockwaves, frost auras) | **Adopt (C++ GDExtension + free VFX libraries)** |
| **godot_voxel** (`Zylann/godot_voxel`) | Volumetric/destructible voxel terrain *(Overlaps with `Terrain3D`)* | **Skip** in favor of `Terrain3D` + modular cave meshes for sharper PBR visuals & higher FPS |
| **The-Forge** & **ozz-animation** | Low-level C++ DX12/Vulkan renderer & raw C++ skeletal runtime | **Skip** — requires building a whole game engine from scratch; Godot already provides Vulkan Forward+ & `AnimationTree` |

---

## 2. Realistic 3D Asset Pipeline (What Code Can & Cannot Do)
To be completely transparent about AI capabilities:
- **100% AI-Codeable**: Player controller, camera, physics, combat hitboxes, skill trees, D4 inventory/crafting UI, item/affix generator, save/load serialization, monster AI state machines, procedural terrain heightmaps, foliage scatter, lighting/weather shaders, installer/updater pipeline.
- **Requires 3D Asset Files (`.glb` / `.fbx` + PBR Textures)**: Realistic humanoid Warrior/Sorcerer models, skeletal animations, wolves/bears/undead, and rocks/pines cannot be written as raw C# code.
- **Our Practical Solution**:
  1. **Phase 1 (Greybox Vertical Slice)**: Build core combat, camera, UI, and skill tree using clean rigged humanoid mannequins so mechanics feel tight at 120+ FPS immediately.
  2. **Phase 2+ (Realistic Asset Swap)**: Drop in **CC0 / Royalty-Free PBR `.glb` assets** (PolyHaven Nordic pines/rocks/snow PBR materials, Mixamo/CC0 armored knight & robed mage rigs + sword/spell animations, Sketchfab CC0 wildlife/draugr) and/or **AI-generated 3D meshes** (Meshy / Tripo / Hunyuan3D `.glb` exports rigged via Mixamo). Because our entity prefabs separate visuals from combat logic, swapping a placeholder mesh for a realistic `.glb` takes minutes.

---

## 3. Repository Layout, Save Safety & Auto-Updater

### Folder & Git Structure (`C:\Tools\beyond_the_wall`)
```text
C:\Tools\beyond_the_wall\
├── .gitignore                 # Ignores research/, .godot/, build/, bin/, obj/
├── docs\                      # Tracked in Git: Game design, lore, architecture specs
├── research\                  # Git-ignored: AI worker task queues, scratch prototypes, asset staging
├── src\                       # Godot 4 .NET project (Scenes, C# Systems, Shaders, Data JSONs)
└── installer\                 # Packaging & GitHub Release updater scripts
```

### Progress-Safe Save Architecture
- **Install Directory**: `%LOCALAPPDATA%\Programs\BeyondTheWall\` (or user-chosen folder) — holds **only** read-only game binaries and `.pck` asset archives.
- **Save & Settings Directory**: `%LOCALAPPDATA%\BeyondTheWall\Saves\` (Windows `ApplicationData` / Godot `user://`).
  - Versioned JSON/binary character files (`character_<guid>.json` + automatic `.bak` backup before every write) with a `schemaVersion` migration layer.
  - **Result**: Uninstalling, reinstalling, or auto-updating the game executable **never touches or wipes character progress, stash, or settings**.

### GitHub Releases Installer & One-Click Updater
- Use **Velopack** (modern C#/.NET installer & delta-updater framework) or **Inno Setup + GitHub Releases Launcher**:
  1. Pushing a version tag (`v0.1.0`, `v0.2.0`) triggers a GitHub Actions workflow (or local build script) that compiles the x64 Windows release and uploads `BeyondTheWall-Setup.exe` + delta update packages to **GitHub Releases**.
  2. Players download `BeyondTheWall-Setup.exe` once from GitHub.
  3. On startup, the game checks the GitHub Releases API for a newer version, downloads only the changed binary delta in seconds, restarts, and loads the player's existing characters seamlessly.

---

## 4. Phased Development Roadmap

1. **Phase 0 — Repo, Engine Bootstrap & Updater Skeleton**
   - Initialize Git + `.gitignore` (excluding `research/`), set up Godot 4 .NET C# solution, input manager (KB/M + Controller hot-swap), and versioned Save Manager.
2. **Phase 1 — Combat & UI Vertical Slice (Playable Prototype)**
   - 3D third-person camera & movement, Warrior (*Hammer of the Ancients*) + Sorcerer (*Chain Lightning*) core kits, dummy enemies + 1 boss arena, D4-style Character/Inventory UI, Salvage/Crafting bench, and Skill Tree UI.
3. **Phase 2 — Act I: Lapland Frontier & The Gate Trial (Lv 1–20)**
   - Character creation + Myth of the Wall intro, **Rovakylä** town hub, Nordic countryside biome with wildlife/outlaws, Loot table (Common → Unique), and **Level 20 Boss Trial (*Vorna*)** at the Routamuuri Gate.
4. **Phase 3 — Beyond the Wall: Zones 1 & 2 (Lv 20–40)**
   - *Hallankorpi* (Lv 20–30) & *Sysineva* (Lv 30–40), *Kalma* undead + Finnish mythic beasts, Generals, Mini-Bosses, Zone Final Bosses, first **Mythic** drops.
5. **Phase 4 — Endgame North: Zones 3 & 4 + Polish & Installer (Lv 40–60)**
   - *Tunturinhauta* (Lv 40–50) & *Pohjolan Portti* (Lv 50–60), **Louhi** pinnacle fight, realistic PBR lighting/audio polish, RTX performance pass, and GitHub Release installer/auto-updater test.
