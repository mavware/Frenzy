using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds <see cref="WaterFXConfig"/> at Assets/Resources/WaterFXConfig.asset, wiring the NamuFX
/// prefabs to the moments they play at.
///
/// Re-runnable: an existing asset is updated in place rather than replaced, so any tuning done in the
/// inspector survives. Only the prefab references are rewritten - those are the thing that can go stale
/// if the package moves - while the scales and rates are left alone once the asset exists.
/// </summary>
public static class SetupWaterFX
{
    private const string ConfigPath = "Assets/Resources/WaterFXConfig.asset";
    private const string PrefabDir = "Assets/NamuFX/StylizedWaterEffects/Prefabs/";

    [MenuItem("Tools/Frenzy World/Setup Water FX")]
    public static void Run()
    {
        var config = AssetDatabase.LoadAssetAtPath<WaterFXConfig>(ConfigPath);
        bool creating = config == null;
        if (creating)
        {
            config = ScriptableObject.CreateInstance<WaterFXConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        WireRippleWake(config);

        int missing = 0;
        missing += Wire(config.swimTrail, "Bubbles_Vertical_Loop");
        missing += Wire(config.eaten, "Bubbles_Burst");
        missing += Wire(config.bossEaten, "Bubble_Explosion");
        missing += Wire(config.jumpOff, "Water_Splash_A");
        missing += Wire(config.land, "Water_Splash_Multiple");

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (missing > 0)
            Debug.LogWarning($"[Setup Water FX] {missing} prefab(s) not found under {PrefabDir} - is the "
                + "NamuFX package still imported? Those effects will be skipped at runtime.");
        Debug.Log($"[Setup Water FX] {(creating ? "Created" : "Updated")} {ConfigPath}.");
    }

    /// <summary>
    /// Push the code defaults back into the asset, discarding inspector tuning.
    ///
    /// Separate from Setup because the two wants are opposite: Setup is run after moving or reimporting
    /// a package and must not throw away tuning, while this is run after the defaults in
    /// <see cref="WaterFXConfig"/> change and must.
    ///
    /// Copies every serialized field except the object references, rather than a hand-written list of
    /// them. The list version silently skipped any field added later - which it promptly did, leaving a
    /// changed opacity default unapplied - and the references are exactly what Setup owns.
    /// </summary>
    [MenuItem("Tools/Frenzy World/Reset Water FX Tuning")]
    public static void ResetTuning()
    {
        var config = AssetDatabase.LoadAssetAtPath<WaterFXConfig>(ConfigPath);
        if (config == null) { Run(); return; }

        var defaults = ScriptableObject.CreateInstance<WaterFXConfig>();
        var from = new SerializedObject(defaults);
        var to = new SerializedObject(config);

        int copied = 0;
        SerializedProperty p = from.GetIterator();
        for (bool enterChildren = true; p.NextVisible(enterChildren); enterChildren = true)
        {
            if (p.propertyType == SerializedPropertyType.ObjectReference) { enterChildren = false; continue; }
            if (p.propertyPath == "m_Script") continue;
            if (p.hasVisibleChildren) continue;   // let the leaves carry the values

            SerializedProperty target = to.FindProperty(p.propertyPath);
            if (target == null) continue;
            to.CopyFromSerializedProperty(p);
            copied++;
        }

        to.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(defaults);

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Reset Water FX Tuning] {copied} tuning values restored from WaterFXConfig.cs; "
            + "prefab and material references left as Setup wired them.");
    }

    /// <summary>
    /// Find or create the wake material. Created as a real asset rather than with <c>new Material</c> at
    /// runtime so the shader is pulled into the build by reference - the ocean and skybox shaders are
    /// resolved by name and need Always Included entries; this one deliberately does not.
    /// </summary>
    private static void WireRippleWake(WaterFXConfig config)
    {
        const string matPath = "Assets/Materials/RippleWake.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Frenzy World/Ripple Wake");
            if (shader == null)
            {
                Debug.LogError("[Setup Water FX] Shader 'Frenzy World/Ripple Wake' not found - is "
                    + "Assets/Shaders/RippleWake.shader present and compiling?");
                return;
            }
            mat = new Material(shader) { name = "RippleWake" };
            AssetDatabase.CreateAsset(mat, matPath);
        }
        config.rippleWakeMaterial = mat;
    }

    private static int Wire(WaterFXConfig.Entry entry, string prefabName)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + prefabName + ".prefab");
        entry.prefab = prefab;
        return prefab == null ? 1 : 0;
    }
}
