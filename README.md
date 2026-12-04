# Beyond the Wall

A dark-fantasy 3D third-person Action RPG for Windows x64 PC set in mythic **Finnish Lapland**, blending grounded third-person combat with **Diablo IV / Path of Exile 2** skill trees, itemization, and *Kalevala*-inspired dark folklore.

## Documentation
- [01 — Vision, World & Story](docs/01_vision_and_story.md)
- [02 — Gameplay Systems, UI & Itemization](docs/02_gameplay_systems.md)
- [03 — Technical Architecture, Delivery & Roadmap](docs/03_technical_architecture.md)

## Core Tech Stack
- **Engine**: Godot 4 (.NET / C#, Vulkan Forward+)
- **Physics & Navigation**: Built-in **Jolt Physics** & **Recast Navigation** (`NavigationServer3D`)
- **World & Procedural Gen**: **Terrain3D**, **FastNoise2**, and **Material Maker** PBR pipelines
- **VFX**: **Effekseer** (`EffekseerForGodot4`)
- **Save Safety**: Player characters and stash are persisted in `%LOCALAPPDATA%\BeyondTheWall\Saves\`, completely isolated from game binaries and updates.
