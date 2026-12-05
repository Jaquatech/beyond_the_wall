# Beyond the Wall

A dark-fantasy 3D third-person Action RPG for Windows x64 PC set in mythic **Finnish Lapland**, blending grounded third-person traversal & combat with **Diablo IV / Path of Exile 2** skill trees, *The Witcher 3*-inspired Finnish crafting & dismantling, and *Kalevala* / *Rare Exports* dark winter folklore.

---

## Windows Playtester & Collaborator Setup Guide

Follow these steps on **Windows 10 / 11 (x64)** with a Vulkan 1.2+ capable GPU (NVIDIA GTX 1060 / RTX series, AMD RX 580+, or modern Intel Arc) to clone, build, and playtest locally.

### 1. Install Required Prerequisites (One-Time)

Open **PowerShell** (or Windows Terminal) and install **Git**, **Git LFS**, and the **.NET 8 SDK** using `winget` (skip any you already have installed):

```powershell
winget install --id Git.Git -e --source winget
winget install --id GitHub.GitLFS -e --source winget
winget install --id Microsoft.DotNet.SDK.8 -e --source winget
```

> **Important:** After installing Git, Git LFS, or .NET 8 for the first time, **close and reopen PowerShell** so your `PATH` refreshes, then enable Git LFS once:
> ```powershell
> git lfs install
> ```

*(Note: You do **not** need to manually install Godot! `.\scripts\dev.ps1` automatically downloads and configures the exact portable **Godot v4.7.2-stable .NET (win64)** engine into `research\toolchain\godot\` on first run.)*

---

### 2. Clone the Repository & Run First-Time Setup

```powershell
git clone https://github.com/Jaquatech/beyond_the_wall.git
cd beyond_the_wall

# If PowerShell blocks local scripts on a fresh Windows install, allow scripts for the current user:
Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser

# Downloads Godot 4.7.2 .NET automatically, pulls Git LFS art/audio/DLLs, imports GDExtensions, builds C#, and runs self-tests:
.\scripts\dev.ps1 setup
```

---

### 3. Launch the Game

Anytime you want to build and play:

```powershell
.\scripts\dev.ps1
```

---

### 4. Pulling New Updates Before Each Playtest Session

Whenever new commits are pushed to GitHub, run **one command** to pull the latest code + Git LFS artwork/voiceovers, recompile C#, and launch straight into the game:

```powershell
.\scripts\dev.ps1 update
```

*(Or manually: `git pull origin main` followed by `git lfs pull`, then `.\scripts\dev.ps1`.)*

> **Save File Safety:** All your characters (`character_*.json`) and class-shared Town Storage Strongboxes (`stash_warrior.json`, `stash_sorcerer.json`) are saved outside the repo in `%LOCALAPPDATA%\BeyondTheWall\Saves\` (`C:\Users\<YourName>\AppData\Local\BeyondTheWall\Saves`). Pulling new Git updates will **never** overwrite or wipe your characters!

---

## Useful Developer & Verification Commands

| Command | Description |
| :--- | :--- |
| `.\scripts\dev.ps1` *(or `play`)* | Compiles C# and launches **Beyond the Wall** |
| `.\scripts\dev.ps1 update` | Runs `git pull` + `git lfs pull`, compiles C#, and launches the game |
| `.\scripts\dev.ps1 setup` | Verifies `.NET 8` & `Git LFS`, auto-downloads Godot 4.7.2 .NET, imports assets, and runs `--self-test` |
| `.\scripts\dev.ps1 test` | Runs the automated headless C# & RPG verification suite (`--self-test`) |
| `.\scripts\dev.ps1 smoke-gpu` | Boots Vulkan Forward+, Terrain3D, Player, and UI for 20 frames to verify GPU rendering |
| `.\scripts\dev.ps1 editor` | Opens `src/project.godot` inside the Godot 4.7.2 .NET Editor |

*(Optional: If you already have Godot 4.7.2 .NET installed elsewhere and want to use your own copy, set `$env:GODOT_MONO_EXE = "C:\Path\To\Godot_v4.7.2-stable_mono_win64.exe"`.)*

---

## In-Game Controls Quick Reference

- **Movement & Camera**: `W A S D` Move • **Hold Right Mouse** (or move mouse) Rotate Camera • **Mouse Wheel** Zoom • `Space` Jump • `Shift` Dodge Roll *(or Gallop while mounted!)*
- **Combat**: `Left Click` Primary Skill • `Right Click` Core Skill • `1` `2` `3` `4` Action Bar Skills • `R` Use Healing Potion
- **Frontier & Town**:
  - `E` Interact *(Talk to Villagers, Open Runic Caches, Invoke Seita Shrines, Unseal Cursed Cairns, Use Roadside Signposts, or Open Town Strongbox / Portal)*
  - `Z` Summon / Dismount **Valkko the Lapland Reindeer** *(unlocked via Ukko Joulupukki's quest in Rovakylä)*
  - `F` **Blacksmith Forge** *(Rovakylä Town — Dismantle gear, forge Quest Smithing Diagrams, etch 1/1 Temper, and upgrade +1%–20%)*
  - `B` **Class-Shared Town Storage Strongbox** *(Rovakylä Town — 10 Gold-expandable tabs shared across same-class heroes)*
  - `V` **Frontier Waystone Portal** *(Rovakylä Town — Portal directly to any discovered Roadside Signpost)*
- **Menus & Overlays**: `C` Character & Carry Pack (`20` items / weight limit) • `K` Skill Tree • `J` Quest Journal & Illustrated Tales • `M` World Map • `P` Pause • `G` Toggle FPS Graph • `Esc` System Menu

---

## Troubleshooting

- **Missing textures, silent story voiceovers, or `Terrain3D` load errors after cloning:**
  Make sure **Git LFS** is installed (`winget install GitHub.GitLFS`), then run:
  ```powershell
  git lfs install
  git lfs pull
  Remove-Item -Recurse -Force .\src\.godot
  .\scripts\dev.ps1 setup
  ```
- **`.NET SDK not found` or `MSB4236: The SDK 'Godot.NET.Sdk/4.7.2' specified could not be found`:**
  Install the .NET 8 SDK (`winget install Microsoft.DotNet.SDK.8`), restart PowerShell, and ensure you have internet access on the very first build so NuGet can cache `Godot.NET.Sdk/4.7.2`.

---

## Architecture & Design Docs
- [01 — Vision, World & Story](docs/01_vision_and_story.md)
- [02 — Gameplay Systems, UI & Itemization](docs/02_gameplay_systems.md)
- [03 — Technical Architecture, Delivery & Roadmap](docs/03_technical_architecture.md)
