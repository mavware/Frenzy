using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes a fish's world size depend on its size tier and nothing else.
///
/// Every visual prefab shipped with meshScale = 50 regardless of how large its model actually is, and the
/// pack's models vary about sixfold in model space (ParrotFish is 0.818 long, AngelFish 0.14). The result
/// was that world size tracked whichever species the spawner happened to pick rather than the tier: an
/// ordinary tier-5 ParrotFish came out at 40.9 units while the level-3 boss was only 36.7, and the StingRay
/// boss reached 126.5 - 40% of the way around the globe.
///
/// This sets each prefab's meshScale to TargetLengthAtScale1 / its own model length, so Fish.sizeTier is
/// once again the single stat that decides size, exactly as the architecture intends.
/// </summary>
public static class NormalizeFishMeshScale
{
    private const string VisualFolder = "Assets/Resources/AIFishVisuals";

    /// <summary>
    /// Nose-to-tail length, in world units, that a fish of scale 1 should be. Anchored to the current
    /// tier-1 ClownFish (4.56 units at scale 0.9, so ~5.07 at scale 1) so tiers 0 and 1 - the fish the
    /// player meets first - keep the size they have today.
    /// </summary>
    private const float TargetLengthAtScale1 = 5f;

    [MenuItem("Tools/Globe Frenzy/Normalize Fish Mesh Scale")]
    public static void Normalize()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { VisualFolder });
        if (guids.Length == 0)
        {
            Debug.LogWarning($"[NormalizeFishMeshScale] No prefabs under {VisualFolder}.");
            return;
        }

        var changes = new List<string>();
        int skipped = 0;

        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                EditorUtility.DisplayProgressBar("Normalize Fish Mesh Scale", path, (float)i / guids.Length);

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { skipped++; continue; }

                float modelLength = MeasureModelLength(asset);
                if (modelLength <= 0.0001f)
                {
                    Debug.LogWarning($"[NormalizeFishMeshScale] Could not measure {path}; left unchanged.");
                    skipped++;
                    continue;
                }

                float newScale = TargetLengthAtScale1 / modelLength;

                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var settings = contents.GetComponent<AIFishVisualSettings>();
                    if (settings == null) { skipped++; continue; }

                    var so = new SerializedObject(settings);
                    var prop = so.FindProperty("meshScale");
                    float oldScale = prop.floatValue;
                    if (Mathf.Approximately(oldScale, newScale)) { skipped++; continue; }

                    prop.floatValue = newScale;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, path);

                    changes.Add($"{Path.GetFileNameWithoutExtension(path)}: modelLength {modelLength:F3}, "
                        + $"meshScale {oldScale:F1} -> {newScale:F1} "
                        + $"(length at scale 1: {modelLength * oldScale:F1} -> {modelLength * newScale:F1})");
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        foreach (string line in changes.OrderBy(x => x)) Debug.Log("[NormalizeFishMeshScale] " + line);
        Debug.Log($"[NormalizeFishMeshScale] Rescaled {changes.Count} prefab(s), skipped {skipped}. "
            + $"Every fish is now {TargetLengthAtScale1} units long at scale 1, so size follows tier alone.");
    }

    /// <summary>
    /// Nose-to-tail extent in the prefab's own space. Uses Mesh.bounds corners rather than vertices, since
    /// the models import with Read/Write disabled. Z is the length axis for every model in this pack.
    /// </summary>
    private static float MeasureModelLength(GameObject prefab)
    {
        Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        bool any = false;

        foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            if (mesh == null)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (mesh == null) continue;

            Matrix4x4 m = toRoot * r.transform.localToWorldMatrix;
            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 p = m.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                any = true;
            }
        }

        return any ? (max - min).z : 0f;
    }
}
