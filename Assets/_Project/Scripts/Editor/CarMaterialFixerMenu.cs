using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WapisChalo.Editor
{
    public static class CarMaterialFixerMenu
    {
        private const string CarsFolder = "Assets/_Project/Models/Cars";
        private const string TexturesFolder = CarsFolder + "/textures";

        [MenuItem("Wapis Chalo/Fix Car Materials (HDRP)")]
        public static void FixMaterials()
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { CarsFolder });
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder });

            List<Texture2D> baseTextures = new List<Texture2D>();
            List<Texture2D> normalTextures = new List<Texture2D>();

            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) continue;

                string lower = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (IsNormalMapName(lower)) normalTextures.Add(tex);
                else if (IsNonColorName(lower)) continue; // Skip roughness/metal/AO from albedo candidates
                else baseTextures.Add(tex);
            }

            Shader hdrpLit = Shader.Find("HDRP/Lit");
            if (hdrpLit == null)
            {
                Debug.LogError("[WapisChalo] HDRP/Lit shader not found.");
                return;
            }

            int updated = 0;
            for (int i = 0; i < matGuids.Length; i++)
            {
                string matPath = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) continue;

                string matNameLower = mat.name.ToLowerInvariant();
                if (matNameLower.Contains("glass"))
                {
                    Debug.Log($"[WapisChalo] Skipped glass material (kept transparent): {mat.name}");
                    continue;
                }

                Undo.RecordObject(mat, "Fix Car HDRP Material");
                mat.shader = hdrpLit;

                Texture2D bestBase = FindBestMatch(mat.name, baseTextures, false);
                if (bestBase != null)
                {
                    mat.SetTexture("_BaseColorMap", bestBase);
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetOverrideTag("RenderType", "");
                    Debug.Log($"[WapisChalo] {mat.name} -> BaseColor = {bestBase.name}");
                }
                else
                {
                    Debug.LogWarning($"[WapisChalo] No matching BaseColor texture found for {mat.name}. Checked {baseTextures.Count} textures.");
                }

                Texture2D bestNormal = FindBestMatch(mat.name, normalTextures, true);
                if (bestNormal != null)
                {
                    mat.SetTexture("_NormalMap", bestNormal);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_NormalScale", 1f);
                    Debug.Log($"[WapisChalo] {mat.name} -> NormalMap = {bestNormal.name}");
                }

                mat.SetFloat("_Smoothness", 0.45f);
                EditorUtility.SetDirty(mat);
                updated++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WapisChalo] Car material fix complete. Updated {updated} opaque materials, skipped glass. Press Ctrl+S to save scene.");
        }

        private static bool IsNormalMapName(string lowerName)
        {
            return lowerName.Contains("normal") || lowerName.Contains("_nor") ||
                   lowerName.Contains("nor_") || lowerName.EndsWith("_n") || lowerName.Contains("_n.") ||
                   lowerName.Contains("bump") || lowerName.Contains("_norm");
        }

        private static bool IsNonColorName(string lowerName)
        {
            return lowerName.Contains("rough") || lowerName.Contains("metal") ||
                   lowerName.Contains("metallic") || lowerName.Contains("occlusion") ||
                   lowerName.Contains("_ao") || lowerName.Contains("ambientocclusion") ||
                   lowerName.Contains("specular") || lowerName.Contains("opacity") ||
                   lowerName.Contains("alpha");
        }

        private static string Normalize(string s)
        {
            char[] arr = s.ToLowerInvariant().ToCharArray();
            List<char> clean = new List<char>();
            for (int i = 0; i < arr.Length; i++)
            {
                if (char.IsLetterOrDigit(arr[i])) clean.Add(arr[i]);
            }
            return new string(clean.ToArray());
        }

        private static Texture2D FindBestMatch(string matName, List<Texture2D> candidates, bool normalMode)
        {
            string normMat = Normalize(matName);
            // Strip common wrappers to get the distinguishing core like "chevyimpala01a"
            string core = normMat
                .Replace("inst", "")
                .Replace("mat", "")
                .TrimStart('m');

            string[] parts = { "a", "b", "c" };
            char variant = ' ';
            foreach (string v in new[] { "01a", "01b", "01c" })
            {
                if (core.Contains(v)) variant = v[v.Length - 1];
            }
            // Fallback single-letter A/B/C from original name segments
            string[] segments = matName.Split('_');
            for (int s = segments.Length - 1; s >= 0; s--)
            {
                string seg = segments[s].Trim().ToLowerInvariant();
                if (seg == "a" || seg == "b" || seg == "c") { variant = seg[0]; break; }
            }

            Texture2D best = null;
            int bestScore = -1;

            for (int i = 0; i < candidates.Count; i++)
            {
                Texture2D tex = candidates[i];
                string normTex = Normalize(tex.name);

                int score = 0;
                // Strong match: full shared core words like chevy and impala
                if (core.Length >= 4 && normTex.Contains(core)) score += 10;
                if (normTex.Contains("chevy") && core.Contains("chevy")) score += 4;
                if (normTex.Contains("impala") && core.Contains("impala")) score += 4;

                // Variant letter match (avoid false positives: look for 01a or _a or a_ boundaries)
                if (variant != ' ')
                {
                    string lowerTex = tex.name.ToLowerInvariant();
                    string va = variant.ToString();
                    if (normTex.Contains("01" + va)) score += 6;
                    if (lowerTex.Contains("_" + va + "_") || lowerTex.Contains("_" + va + ".") ||
                        lowerTex.Contains("_" + va + " ") || lowerTex.StartsWith(va + "_") ||
                        lowerTex.Contains(va + "_basecolor") || lowerTex.Contains(va + "_diffuse")) score += 5;
                    // Penalize if texture clearly belongs to a DIFFERENT variant letter
                    char other1 = variant == 'a' ? 'b' : 'a';
                    char other2 = variant == 'c' ? 'b' : 'c';
                    if (normTex.Contains("01" + other1) || normTex.Contains("01" + other2)) score -= 8;
                }

                if (normalMode)
                {
                    if (normTex.Contains("normal") || normTex.Contains("nor")) score += 2;
                }
                else
                {
                    if (normTex.Contains("basecolor") || normTex.Contains("albedo") ||
                        normTex.Contains("diffuse") || normTex.Contains("color")) score += 3;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = tex;
                }
            }

            // Only accept if there's at least some positive link to this material, unless only 1 base texture exists total
            if (bestScore >= 4 || candidates.Count == 1) return best;
            return null;
        }
    }
}
