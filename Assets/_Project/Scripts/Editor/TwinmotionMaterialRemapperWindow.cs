using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WapisChalo.Editor
{
    /// <summary>
    /// Batch utility for preparing Twinmotion FBX exports for Unity HDRP:
    /// - Upgrades legacy Standard materials to HDRP/Lit preserving common PBR maps.
    /// - Converts _COL / UCX_ collision proxy meshes into invisible MeshColliders.
    /// - Audits meshes for lightmap UVs and textures exceeding the 2048 px VRAM budget.
    /// </summary>
    public sealed class TwinmotionMaterialRemapperWindow : EditorWindow
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseColorMapId = Shader.PropertyToID("_BaseColorMap");
        private static readonly int NormalMapId = Shader.PropertyToID("_NormalMap");
        private static readonly int NormalScaleId = Shader.PropertyToID("_NormalScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");
        private static readonly int EmissiveColorMapId = Shader.PropertyToID("_EmissiveColorMap");
        private static readonly int AlphaCutoffEnableId = Shader.PropertyToID("_AlphaCutoffEnable");
        private static readonly int AlphaCutoffId = Shader.PropertyToID("_AlphaCutoff");
        private static readonly int DoubleSidedEnableId = Shader.PropertyToID("_DoubleSidedEnable");
        private static readonly int SurfaceTypeId = Shader.PropertyToID("_SurfaceType");

        private string _targetFolder = TwinmotionFbxPostprocessor.TwinmotionImportRoot.TrimEnd('/');
        private bool _enableDoubleSidedForCutout = true;
        private string _lastLog = string.Empty;

        [MenuItem("Wapis Chalo/Twinmotion/FBX Material Remapper")]
        public static void Open()
        {
            TwinmotionMaterialRemapperWindow window = GetWindow<TwinmotionMaterialRemapperWindow>("Twinmotion FBX");
            window.minSize = new Vector2(460f, 340f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Twinmotion FBX → HDRP Pipeline Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            EditorGUILayout.BeginHorizontal();
            _targetFolder = EditorGUILayout.TextField("Target Folder", _targetFolder);
            if (GUILayout.Button("Reset", GUILayout.Width(58f)))
            {
                _targetFolder = TwinmotionFbxPostprocessor.TwinmotionImportRoot.TrimEnd('/');
            }
            EditorGUILayout.EndHorizontal();

            _enableDoubleSidedForCutout = EditorGUILayout.ToggleLeft(
                "Enable Double-Sided on alpha-cutout materials (foliage/fences)",
                _enableDoubleSidedForCutout);

            EditorGUILayout.Space(10f);
            if (GUILayout.Button("1. Upgrade Materials in Folder to HDRP/Lit", GUILayout.Height(30f)))
            {
                UpgradeMaterialsInFolder(_targetFolder, _enableDoubleSidedForCutout);
            }

            if (GUILayout.Button("2. Audit Folder Textures (> 2048 px) & FBX Lightmap UVs", GUILayout.Height(26f)))
            {
                AuditFolder(_targetFolder);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox(
                "Select one or more root GameObjects in the Hierarchy, then click below to convert " +
                "child meshes ending with '_COL' or starting with 'UCX_' into invisible MeshColliders.",
                MessageType.Info);

            if (GUILayout.Button("3. Convert _COL / UCX_ Proxies on Selection", GUILayout.Height(26f)))
            {
                ConvertCollisionProxiesOnSelection();
            }

            if (!string.IsNullOrEmpty(_lastLog))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_lastLog, MessageType.None);
            }
        }

        private void UpgradeMaterialsInFolder(string folder, bool doubleSidedCutout)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                _lastLog = $"Folder not found: {folder}";
                return;
            }

            Shader hdrpLit = Shader.Find("HDRP/Lit");
            if (hdrpLit == null)
            {
                _lastLog = "Shader 'HDRP/Lit' not found. Ensure HDRP package is active.";
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folder });
            int upgraded = 0;

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null || mat.shader == hdrpLit)
                    {
                        continue;
                    }

                    // Capture legacy Standard properties before switching shader.
                    Color baseColor = mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
                    Texture baseMap = mat.HasProperty(MainTexId) ? mat.GetTexture(MainTexId) : null;
                    Vector2 scale = mat.HasProperty(MainTexId) ? mat.GetTextureScale(MainTexId) : Vector2.one;
                    Vector2 offset = mat.HasProperty(MainTexId) ? mat.GetTextureOffset(MainTexId) : Vector2.zero;
                    Texture normalMap = mat.HasProperty(BumpMapId) ? mat.GetTexture(BumpMapId) : null;
                    float normalScale = mat.HasProperty(BumpScaleId) ? mat.GetFloat(BumpScaleId) : 1f;
                    float metallic = mat.HasProperty(MetallicId) ? mat.GetFloat(MetallicId) : 0f;
                    float smoothness = mat.HasProperty(GlossinessId) ? mat.GetFloat(GlossinessId) : 0.35f;
                    Texture emissiveMap = mat.HasProperty(EmissionMapId) ? mat.GetTexture(EmissionMapId) : null;
                    Color emissiveColor = mat.HasProperty(EmissionColorId) ? mat.GetColor(EmissionColorId) : Color.black;
                    float cutoff = mat.HasProperty(CutoffId) ? mat.GetFloat(CutoffId) : 0.5f;
                    int legacyMode = mat.HasProperty(ModeId) ? Mathf.RoundToInt(mat.GetFloat(ModeId)) : 0;

                    Undo.RecordObject(mat, "Upgrade Material to HDRP/Lit");
                    mat.shader = hdrpLit;

                    mat.SetColor(BaseColorId, baseColor);
                    if (baseMap != null)
                    {
                        mat.SetTexture(BaseColorMapId, baseMap);
                        mat.SetTextureScale(BaseColorMapId, scale);
                        mat.SetTextureOffset(BaseColorMapId, offset);
                    }

                    if (normalMap != null)
                    {
                        EnsureNormalMapImporter(normalMap);
                        mat.SetTexture(NormalMapId, normalMap);
                        mat.SetFloat(NormalScaleId, normalScale);
                        mat.EnableKeyword("_NORMALMAP");
                    }

                    mat.SetFloat(MetallicId, metallic);
                    mat.SetFloat(SmoothnessId, smoothness);

                    if (emissiveMap != null || emissiveColor.maxColorComponent > 0.001f)
                    {
                        if (emissiveMap != null)
                        {
                            mat.SetTexture(EmissiveColorMapId, emissiveMap);
                            mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                        }
                        mat.SetColor(EmissiveColorId, emissiveColor);
                    }

                    // Legacy Standard Mode: 1 = Cutout, 2 = Fade, 3 = Transparent
                    if (legacyMode == 1)
                    {
                        mat.SetFloat(AlphaCutoffEnableId, 1f);
                        mat.SetFloat(AlphaCutoffId, cutoff);
                        mat.EnableKeyword("_ALPHATEST_ON");
                        if (doubleSidedCutout)
                        {
                            mat.SetFloat(DoubleSidedEnableId, 1f);
                            mat.EnableKeyword("_DOUBLESIDED_ON");
                        }
                    }
                    else if (legacyMode == 2 || legacyMode == 3)
                    {
                        mat.SetFloat(SurfaceTypeId, 1f);
                    }

                    EditorUtility.SetDirty(mat);
                    upgraded++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            _lastLog = $"Scanned {guids.Length} material(s). Upgraded {upgraded} to HDRP/Lit.";
            Debug.Log($"[WapisChalo] {_lastLog}");
        }

        private static void EnsureNormalMapImporter(Texture texture)
        {
            string texPath = AssetDatabase.GetAssetPath(texture);
            if (string.IsNullOrEmpty(texPath))
            {
                return;
            }

            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
        }

        private void AuditFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                _lastLog = $"Folder not found: {folder}";
                return;
            }

            int oversizedTextures = 0;
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && importer.maxTextureSize > 2048)
                {
                    oversizedTextures++;
                    Debug.LogWarning($"[WapisChalo][VRAM Budget] Texture exceeds 2048 px cap: {path}");
                }
            }

            int missingLightmapUvs = 0;
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && !importer.generateSecondaryUV)
                {
                    missingLightmapUvs++;
                    Debug.LogWarning($"[WapisChalo][Lightmap UV] generateSecondaryUV is OFF: {path}");
                }
            }

            _lastLog =
                $"Audit complete for {folder}\n" +
                $"- Textures scanned: {texGuids.Length} | > 2048 px: {oversizedTextures}\n" +
                $"- Models scanned: {modelGuids.Length} | missing secondary UV: {missingLightmapUvs}";
            Debug.Log($"[WapisChalo] {_lastLog}");
        }

        private void ConvertCollisionProxiesOnSelection()
        {
            GameObject[] selection = Selection.gameObjects;
            if (selection == null || selection.Length == 0)
            {
                _lastLog = "Select at least one root GameObject in the Hierarchy first.";
                return;
            }

            List<MeshFilter> proxies = new List<MeshFilter>();
            foreach (GameObject root in selection)
            {
                MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
                foreach (MeshFilter mf in filters)
                {
                    string name = mf.gameObject.name;
                    if (name.EndsWith("_COL", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("UCX_", StringComparison.OrdinalIgnoreCase))
                    {
                        proxies.Add(mf);
                    }
                }
            }

            int converted = 0;
            foreach (MeshFilter mf in proxies)
            {
                GameObject go = mf.gameObject;
                if (mf.sharedMesh == null)
                {
                    continue;
                }

                MeshCollider col = go.GetComponent<MeshCollider>();
                if (col == null)
                {
                    col = Undo.AddComponent<MeshCollider>(go);
                }

                Undo.RecordObject(col, "Assign Proxy MeshCollider");
                col.sharedMesh = mf.sharedMesh;

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Undo.RecordObject(mr, "Hide Collision Proxy Renderer");
                    mr.enabled = false;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }

                converted++;
            }

            _lastLog = $"Converted {converted} collision proxy mesh(es) into invisible MeshColliders.";
            Debug.Log($"[WapisChalo] {_lastLog}");
        }
    }
}
