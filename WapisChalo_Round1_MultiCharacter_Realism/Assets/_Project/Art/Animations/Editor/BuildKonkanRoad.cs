using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Put models in Assets/_Project/Art/Jungle/Trees, Bushes and Grass, then use Tools > Build Konkan Road.
// Also upgrades the wet asphalt with seamless aggregate albedo + normal maps and faded lane lines.
public static class BuildKonkanRoad
{
    const string Root = "Assets/_Project/Art/Jungle/";
    const string TextureFolder = "Assets/_Project/Art/Textures";
    const float Start = -20f, End = 140f;

    [MenuItem("Tools/Build Konkan Road")]
    public static void BuildNow()
    {
        var old = GameObject.Find("KonkanRoad");
        if (old) Object.DestroyImmediate(old);
        var parent = new GameObject("KonkanRoad").transform;
        Random.InitState(7);

        var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.name = "WetAsphalt";
        road.transform.SetParent(parent, false);
        road.transform.position = new Vector3(0f, -0.09f, (Start + End) / 2f);
        road.transform.localScale = new Vector3(6f, 0.2f, End - Start);
        road.GetComponent<Renderer>().sharedMaterial = AsphaltMaterial();

        BuildRoadMarkings(parent);

        Scatter(parent, "Trees", 3.5f, 4f, 6f, 8f, 12f, 8f);   // trees lean over the road
        Scatter(parent, "Trees", 5f, 8f, 14f, 9f, 14f, 0f);    // second row, forms the dark wall
        Scatter(parent, "Bushes", 1.3f, 3.6f, 6f, 0.8f, 2f, 0f);
        Scatter(parent, "Grass", 0.7f, 3f, 4.5f, 0.25f, 0.6f, 0f);

        EditorSceneManager.MarkAllScenesDirty();
        AssetDatabase.SaveAssets();
        Debug.Log("[WapisChalo] KonkanRoad rebuilt with normal-mapped wet asphalt and lane markings. " +
                  "If jungle folders are empty, add tree/bush/grass prefabs and run Tools > Build Konkan Road again.");
    }

    static void BuildRoadMarkings(Transform parent)
    {
        var paint = SimpleMaterial("Lane_Paint_Faded_Wet", new Color(0.5f, 0.49f, 0.43f), 0.48f);
        var markings = new GameObject("Road_Markings").transform;
        markings.SetParent(parent, false);

        // Broken centre line. Sits 5mm above road top (0.01) to avoid z-fighting at grazing night angles.
        for (float z = Start + 2f; z < End; z += 7.5f)
            PaintQuad(markings, "Centre_Dash", new Vector3(0f, 0.015f, z), new Vector3(0.11f, 0.004f, 3.4f), paint);

        // Faded edge lines in segments so they can break up like real road paint.
        for (float z = Start; z < End; z += 12f)
        {
            float length = Mathf.Min(11.2f, End - z);
            for (int side = -1; side <= 1; side += 2)
                PaintQuad(markings, "Edge_Line", new Vector3(side * 2.76f, 0.015f, z + length * 0.5f), new Vector3(0.085f, 0.004f, length), paint);
        }
    }

    static void PaintQuad(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
    }

    static void Scatter(Transform parent, string folder, float spacing, float near, float far,
        float minHeight, float maxHeight, float lean)
    {
        var guids = AssetDatabase.IsValidFolder(Root + folder)
            ? AssetDatabase.FindAssets("t:GameObject", new[] { Root + folder })
            : new string[0];
        if (guids.Length == 0) { Debug.LogWarning("[WapisChalo] No prefab models in " + Root + folder + " (folder may be empty)."); return; }

        foreach (float side in new[] { -1f, 1f })
        for (float z = Start; z < End; z += spacing)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[Random.Range(0, guids.Length)]);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Object.DestroyImmediate(item); continue; }

            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = Random.Range(minHeight, maxHeight) / Mathf.Max(bounds.size.y, 0.01f);

            var holder = new GameObject(folder).transform;
            holder.SetParent(parent);
            item.transform.SetParent(holder, true);
            item.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            holder.localScale = Vector3.one * scale;
            holder.position = new Vector3(side * Random.Range(near, far), 0f, z + Random.Range(-1f, 1f));
            holder.rotation = Quaternion.Euler(0f, 0f, side * lean) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }
    }

    static Material AsphaltMaterial()
    {
        Texture2D albedo = BuildAsphaltTexture(false);
        Texture2D normal = BuildAsphaltTexture(true);
        var material = SimpleMaterial("WetAsphalt", Color.white, 0.78f);
        material.SetTexture("_BaseColorMap", albedo);
        material.SetTexture("_NormalMap", normal);
        material.SetTextureScale("_BaseColorMap", new Vector2(1.5f, 38f));
        material.SetTextureScale("_NormalMap", new Vector2(1.5f, 38f));
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        material.SetFloat("_NormalScale", 0.85f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material SimpleMaterial(string name, Color color, float smoothness)
    {
        string path = "Assets/_Project/Art/Materials/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        var material = existing != null ? existing : new Material(Shader.Find("HDRP/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        if (existing == null) AssetDatabase.CreateAsset(material, path);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D BuildAsphaltTexture(bool normalMap)
    {
        const int size = 512;
        var pixels = new Color[size * size];
        var heights = new float[size * size];

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (float)x / size, v = (float)y / size;
            // Periodic value noise keeps every tile seam-free across the 160m road.
            float macro = PeriodicNoise(u * 16f, v * 16f, 16);
            float grain = PeriodicNoise(u * 64f, v * 64f, 64);
            float fine = PeriodicNoise(u * 128f, v * 128f, 128);
            float crackA = Mathf.Abs(PeriodicNoise(u * 8f, v * 8f, 8) - 0.5f);
            float crack = crackA < 0.012f ? (0.012f - crackA) / 0.012f : 0f;
            float h = macro * 0.45f + grain * 0.35f + fine * 0.2f - crack * 0.35f;
            heights[y * size + x] = h;

            if (!normalMap)
            {
                float value = Mathf.Clamp(0.13f + h * 0.12f, 0.07f, 0.28f);
                pixels[y * size + x] = new Color(value * 0.96f, value, value * 1.04f, 1f);
            }
        }

        if (normalMap)
        {
            const float strength = 4.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (heights[y * size + (x + 1) % size] - heights[y * size + (x + size - 1) % size]) * strength;
                float dy = (heights[((y + 1) % size) * size + x] - heights[((y + size - 1) % size) * size + x]) * strength;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        string name = normalMap ? "WetAsphalt_Normal" : "WetAsphalt_Albedo";
        string path = TextureFolder + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float PeriodicNoise(float x, float y, int period)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
        float a = HashGrid(ix, iy, period), b = HashGrid(ix + 1, iy, period);
        float c = HashGrid(ix, iy + 1, period), d = HashGrid(ix + 1, iy + 1, period);
        return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
    }

    static float HashGrid(int x, int y, int period)
    {
        x = ((x % period) + period) % period;
        y = ((y % period) + period) % period;
        uint h = (uint)(x * 374761393 + y * 668265263 + 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / (float)0x01000000;
    }
}
