# Twinmotion → Unity HDRP (FBX) Pipeline Guide

Target Baseline: **1080p @ 60 FPS on GTX 1660 / RTX 2060 (6 GB VRAM)**.

## 1. Twinmotion Export Checklist

1. **Clean the Scene:** Hide cameras, sky/sun rigs, and unused foliage before exporting.
2. **Coordinate & Scale:** Export in meters (`1.0` scale). Place modular building chunks near world origin when possible.
3. **Format:** Export as **FBX** with embedded textures disabled (keep textures in a sibling `Textures/` folder inside `TwinmotionImports/<AreaName>/`) so Git LFS tracks updates efficiently without duplicating binary blobs inside FBX files.
4. **Naming Conventions:**
   - Normal maps: `*_N`, `*_Normal`, `*_nrm`
   - Linear data maps (roughness, metallic, AO, MaskMap, ORM): `*_Mask`, `*_MaskMap`, `*_ORM`, `*_Roughness`, `*_Metallic`, `*_AO`
   - Collision proxy meshes: suffix with `_COL` or prefix with `UCX_`
5. **Polygon & Texture Budgets:** Keep hero props/architecture modular so LOD groups and Occlusion Culling remain effective. Prefer **2K textures max** (1K for small props).

## 2. Drop Location

Place exported FBX files and textures under:

```text
Assets/_Project/Art/Environment/TwinmotionImports/<AreaName>/
```

`TwinmotionFbxPostprocessor` automatically applies:
- `importCameras = false`, `importLights = false`, `importAnimation = false`
- `generateSecondaryUV = true` (lightmap UVs) & MikkTSpace tangents
- `addCollider = false` (prevents heavy auto-MeshColliders)
- External materials ready for HDRP remapping
- Texture streaming enabled, **max 2048 px** cap, automatic `NormalMap` / linear sRGB flags

> **Never modify raw Twinmotion imports directly in level scenes.** Wrap cleaned meshes into Prefabs inside `Assets/_Project/Prefabs/Environment/`.

## 3. Unity Post-Import Steps

1. Run **Wapis Chalo → Twinmotion → FBX Material Remapper**.
2. Click **Upgrade Materials to HDRP/Lit** for your target folder (preserves Base Color/Map, Normal Map, Metallic, Smoothness, Emission, Double-Sided, and Alpha Clip hints).
3. Inspect key materials to pack **MaskMaps** (`R = Metallic`, `G = AO`, `B = Detail`, `A = Smoothness`) where needed.
4. Run **Convert `_COL` / `UCX_` Proxies to MeshColliders** on instantiated environment prefabs (disables shadows/renderers on proxy meshes and assigns `MeshCollider`).
5. Assign appropriate **Rendering Layers** (`Interior` / `Exterior`, `Decal Architecture` / `Decal Props`) and mark static geometry for **APV / Lightmap Baking** and **Occlusion Culling**.
6. Remember to check GitHub **LFS quota** before pushing large Twinmotion exports!
