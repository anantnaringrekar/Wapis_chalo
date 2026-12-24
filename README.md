# Wapis Chalo

First-person horror game built in **Unity 6.7 LTS** with the **High Definition Render Pipeline (HDRP)**.

## Tech Stack & Targets

- **Engine:** Unity `6000.7.1f1` (pinned in `ProjectSettings/ProjectVersion.txt`)
- **Render Pipeline:** HDRP `17.7.0` (Direct3D 12 primary, Direct3D 11 fallback, Linear color space)
- **Input:** Unity Input System (`6.7.0`, new Input System only)
- **IDE:** Visual Studio Community / JetBrains Rider
- **Environment Pipeline:** Twinmotion → **FBX** → Unity HDRP (`Assets/_Project/Art/Environment/TwinmotionImports/`)
- **Performance Baseline:** **1080p @ 60 FPS** on **GTX 1660 / RTX 2060** class GPUs

## Getting Started (GitHub Collaboration)

1. Install **Git** and **Git LFS**:
   ```bash
   git lfs install
   ```
2. Clone the repository:
   ```bash
   git clone https://github.com/anantnaringrekar/Wapis_chalo.git
   ```
3. Open the project folder in **Unity Hub** using **Unity `6000.7.1f1`**.
   - Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, or generated `.csproj`/`.sln` files.
   - Always keep `.meta` files paired with their assets when moving/renaming inside Unity.

## Branching & Scene Collaboration Rules

- `main`: stable milestone builds only (avoid direct pushes once collaboration ramps up).
- `develop`: active integration branch.
- `feature/<area>-<short-desc>` / `fix/<short-desc>`: short-lived pull request branches.
- **Unity scenes (`.unity`) are difficult to merge:** treat scenes as single-owner while editing. Use personal scenes in `Assets/_Project/Scenes/Sandboxes/` for prototyping, and prefer **Prefabs** and additive sub-scenes for shared levels.
- **Large binary assets (FBX, textures, audio, baked lighting):** tracked via **Git LFS** (`.gitattributes`). Check repository LFS quota before pushing large Twinmotion exports.

## Project Structure

All game-authored files live under `Assets/_Project/`:

- `Art/` — Environment (`TwinmotionImports/`, `Architecture/`, `Props/`, `Foliage/`), Characters, Materials, Shaders, Textures, Decals, VFX, UI
- `Audio/` — Mixers, Ambience, Foley, SFX, Voice, Music
- `Data/` — `ScriptableObject` configs and assets
- `Input/` — Input Action assets
- `Prefabs/` — Core, Player, Interactables, AI, Environment, Lighting, UI
- `Scenes/` — `Boot/`, `Menus/`, `Levels/`, `Sandboxes/`
- `Scripts/` — `Runtime/` (`WapisChalo.Runtime`), `Editor/` (`WapisChalo.Editor`), `Tests/` (`WapisChalo.Tests.EditMode`, `WapisChalo.Tests.PlayMode`)
- `Settings/` — Project HDRP & Quality configs (legacy template `Assets/Settings/` remains active until Phase 1 migration)

## Code Hygiene Note

`Enter Play Mode Options` has **Disable Domain Reload** enabled for fast iteration. Avoid mutable static state, or explicitly reset static fields/events using `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.

## Roadmap Overview

- **Phase 0:** Foundation cleanup, LFS/EditorConfig, `_Project/` scaffold & `.asmdef` boundaries *(in progress)*
- **Phase 1:** HDRP quality tiers tuned for GTX 1660 / RTX 2060, horror Volume Profiles, Twinmotion FBX import & material remap pipeline, physics/light/decal layers
- **Phase 2:** Core systems (`InputReader`, `GameStateManager`, additive scene flow), First-Person Controller, footsteps/audio mixer, flashlight, interaction framework
- **Phase 3:** ProBuilder greybox & first playable loop, HUD/settings, checkpoint JSON save/load
- **Phase 4:** Horror Director, Stalker AI, Timeline sequences, localized Hindi/English subtitles & notes
- **Phase 5:** Twinmotion art integration, LOD/occlusion/APV optimization, profiling across all 3 tiers, QA & Windows builds
