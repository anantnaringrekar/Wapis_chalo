using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Put models in Assets/_Project/Art/Jungle/Trees, Bushes and Grass, then use Tools > Build Konkan Road.
public static class BuildKonkanRoad
{
    const string Root = "Assets/_Project/Art/Jungle/";
    const float Start = -20f, End = 140f;

    [MenuItem("Tools/Build Konkan Road")]
    static void Build()
    {
        var old = GameObject.Find("KonkanRoad");
        if (old) Object.DestroyImmediate(old);
        var parent = new GameObject("KonkanRoad").transform;
        Random.InitState(7);

        var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.name = "WetAsphalt";
        road.transform.SetParent(parent);
        road.transform.position = new Vector3(0f, -0.09f, (Start + End) / 2f);
        road.transform.localScale = new Vector3(6f, 0.2f, End - Start);
        road.GetComponent<Renderer>().sharedMaterial = Wet("WetAsphalt", new Color(0.035f, 0.04f, 0.045f), 0.85f);

        Scatter(parent, "Trees", 3.5f, 4f, 6f, 8f, 12f, 8f);   // trees lean over the road
        Scatter(parent, "Trees", 5f, 8f, 14f, 9f, 14f, 0f);    // second row, forms the dark wall
        Scatter(parent, "Bushes", 1.3f, 3.6f, 6f, 0.8f, 2f, 0f);
        Scatter(parent, "Grass", 0.7f, 3f, 4.5f, 0.25f, 0.6f, 0f);

        EditorSceneManager.MarkAllScenesDirty();
    }

    static void Scatter(Transform parent, string folder, float spacing, float near, float far,
        float minHeight, float maxHeight, float lean)
    {
        var guids = AssetDatabase.IsValidFolder(Root + folder)
            ? AssetDatabase.FindAssets("t:GameObject", new[] { Root + folder })
            : new string[0];
        if (guids.Length == 0) { Debug.LogWarning("No models in " + Root + folder); return; }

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

    static Material Wet(string name, Color color, float smoothness)
    {
        var material = new Material(Shader.Find("HDRP/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        var path = "Assets/_Project/Art/Materials/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
