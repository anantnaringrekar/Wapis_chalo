using System;
using UnityEditor;
using UnityEngine;

namespace WapisChalo.Editor
{
    /// <summary>
    /// Enforces consistent, HDRP-ready FBX import settings for assets dropped inside
    /// Assets/_Project/Art/Environment/TwinmotionImports/.
    ///
    /// Leaves all other project assets untouched.
    /// </summary>
    public sealed class TwinmotionFbxPostprocessor : AssetPostprocessor
    {
        public const string TwinmotionImportRoot = "Assets/_Project/Art/Environment/TwinmotionImports/";

        private bool IsInTwinmotionFolder()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string normalized = assetPath.Replace('\\', '/');
            return normalized.StartsWith(TwinmotionImportRoot, StringComparison.OrdinalIgnoreCase);
        }

        private void OnPreprocessModel()
        {
            if (!IsInTwinmotionFolder())
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            // Preserve scale and avoid pulling Twinmotion cameras/lights/unused animations into scenes.
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importVisibility = true;

            // Geometry quality & baking readiness.
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
            importer.weldVertices = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.generateSecondaryUV = true;
            importer.secondaryUVHardAngle = 88f;
            importer.secondaryUVPackMargin = 4f;
            importer.secondaryUVAngleDistortion = 8f;
            importer.secondaryUVAreaDistortion = 15f;

            // Do not auto-bake MeshColliders onto every high-poly Twinmotion mesh;
            // colliders are authored selectively via _COL / UCX_ proxies or simplified prefabs.
            importer.addCollider = false;

            // Keep materials imported in-asset (Unity 6 deprecates ModelImporterMaterialLocation.External);
            // extract or remap materials to HDRP/Lit via the Twinmotion FBX Material Remapper window.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        }

        private void OnPreprocessTexture()
        {
            if (!IsInTwinmotionFolder())
            {
                return;
            }

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            // Enforce VRAM-friendly streaming and max size for GTX 1660 / RTX 2060 (6 GB VRAM budget).
            importer.streamingMipmaps = true;
            importer.streamingMipmapsPriority = 0;
            if (importer.maxTextureSize > 2048)
            {
                importer.maxTextureSize = 2048;
            }

            string lowerName = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (lowerName.EndsWith("_n") ||
                lowerName.EndsWith("_normal") ||
                lowerName.EndsWith("_nrm") ||
                lowerName.Contains("normalmap"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (lowerName.EndsWith("_mask") ||
                     lowerName.EndsWith("_maskmap") ||
                     lowerName.EndsWith("_orm") ||
                     lowerName.EndsWith("_roughness") ||
                     lowerName.EndsWith("_metallic") ||
                     lowerName.EndsWith("_ao") ||
                     lowerName.EndsWith("_height"))
            {
                importer.sRGBTexture = false;
            }
        }
    }
}
