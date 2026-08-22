using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the bird render assets from the models in Assets/Models/Birds, mirroring the AI fish pipeline
/// (visual prefabs -> animator controllers -> spawner picks them up from Resources).
///
/// Unlike the fish, the bird models carry no texture path inside the FBX, and their source material is a
/// built-in Standard alpha-cutout one that renders magenta under URP. So this tool authors the URP material
/// itself: base map from Assets/Models/Birds/Textures, alpha clipping on (the wings and tail are cut-out
/// planes), and double-sided so those planes are visible from both sides.
///
/// Run "Setup Bird Visuals", then Play - BirdSpawner loads Resources/BirdVisuals and Resources/BirdAnimators
/// automatically. Adding another bird species means dropping its FBX in Assets/Models/Birds and re-running.
/// </summary>
public static class CreateBirdVisuals
{
    private const string ModelsFolder = "Assets/Models/Birds";
    private const string TextureFolder = "Assets/Models/Birds/Textures";
    private const string MaterialFolder = "Assets/Materials/Birds";
    private const string PrefabFolder = "Assets/Resources/BirdVisuals";
    private const string AnimatorFolder = "Assets/Resources/BirdAnimators";
    private const string FlyClipName = "Fly";
    /// <summary>Playback rate for the flap cycle. The exported take is 0.30s, which reads as a frantic
    /// buzz at 1.0; this stretches it to a calmer ~0.7s per beat.</summary>
    private const float FlapAnimationSpeed = 0.45f;

    [MenuItem("Tools/Frenzy World/Setup Bird Visuals")]
    public static void SetupBirdVisuals()
    {
        string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        if (modelGuids.Length == 0)
        {
            Debug.LogWarning($"[CreateBirdVisuals] No models found under {ModelsFolder}.");
            return;
        }

        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);
        EnsureFolder(AnimatorFolder);

        int prefabs = 0, controllers = 0, materials = 0;
        foreach (string guid in modelGuids)
        {
            string modelPath = AssetDatabase.GUIDToAssetPath(guid);
            string modelName = Path.GetFileNameWithoutExtension(modelPath);

            if (ConfigureImporter(modelPath)) { /* reimported */ }
            if (ApplyMaterial(modelPath, modelName)) materials++;
            if (CreateVisualPrefab(modelPath, modelName)) prefabs++;
            if (CreateAnimatorController(modelPath, modelName)) controllers++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[CreateBirdVisuals] {materials} material(s), {prefabs} visual prefab(s) in {PrefabFolder}, "
            + $"{controllers} animator controller(s) in {AnimatorFolder}.");
    }

    /// <summary>Name the single flight take and make it loop, so birds flap continuously.</summary>
    private static bool ConfigureImporter(string modelPath)
    {
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null) return false;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return false;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            // The exported take is named "Armature|Scene_Root|Animation|Layer0"; give it a usable name.
            string wanted = clips.Length == 1 ? FlyClipName : FlyClipName + (i + 1);
            if (clips[i].name != wanted) { clips[i].name = wanted; changed = true; }
            if (!clips[i].loopTime) { clips[i].loopTime = true; changed = true; }
        }

        if (!changed) return false;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    /// <summary>
    /// Author a URP alpha-clipped material from the model's diffuse texture and remap the FBX's embedded
    /// material to it, the same external-object-map approach FishMaterialSetup uses.
    /// </summary>
    private static bool ApplyMaterial(string modelPath, string modelName)
    {
        Texture2D texture = FindTexture(modelName);
        if (texture == null)
        {
            Debug.LogWarning($"[CreateBirdVisuals] No texture found for {modelName} under {TextureFolder}. "
                + "The model will render untextured; drop its diffuse PNG there and re-run.");
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("[CreateBirdVisuals] Shader 'Universal Render Pipeline/Lit' not found.");
            return false;
        }

        string materialPath = $"{MaterialFolder}/{modelName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        bool isNew = material == null;
        if (isNew)
            material = new Material(shader);
        else if (material.shader != shader)
            material.shader = shader;

        if (texture != null)
        {
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
        }
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.1f);

        // The source material was TransparentCutout: wings and tail feathers are cut out of flat planes.
        material.SetFloat("_Surface", 0f);        // opaque surface type...
        material.SetFloat("_AlphaClip", 1f);      // ...with alpha clipping
        material.SetFloat("_Cutoff", 0.5f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.SetOverrideTag("RenderType", "TransparentCutout");
        material.renderQueue = (int)RenderQueue.AlphaTest;

        // Those cut-out planes are single-sided, so render both faces (same reason as the fish fins).
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.doubleSidedGI = true;

        if (isNew)
            AssetDatabase.CreateAsset(material, materialPath);
        else
            EditorUtility.SetDirty(material);

        return RemapModelMaterials(modelPath, material);
    }

    /// <summary>Find the diffuse texture for a model: prefer one named after it, else the only one present.</summary>
    private static Texture2D FindTexture(string modelName)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder });
        if (guids.Length == 0) return null;

        Texture2D onlyOne = null;
        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.IndexOf(modelName, System.StringComparison.OrdinalIgnoreCase) >= 0
                || modelName.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (onlyOne == null)
                onlyOne = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        return guids.Length == 1 ? onlyOne : null;
    }

    private static bool RemapModelMaterials(string modelPath, Material material)
    {
        var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null) return false;

        var identifiers = new System.Collections.Generic.List<AssetImporter.SourceAssetIdentifier>();
        foreach (var kv in importer.GetExternalObjectMap())
            if (kv.Key.type == typeof(Material)) identifiers.Add(kv.Key);

        if (identifiers.Count == 0)
        {
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                if (sub is Material embedded)
                    identifiers.Add(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name));
        }
        if (identifiers.Count == 0) return false;

        bool changed = false;
        foreach (var id in identifiers)
        {
            importer.GetExternalObjectMap().TryGetValue(id, out Object current);
            if (current == material) continue;
            importer.AddRemap(id, material);
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();
        return true;
    }

    private static bool CreateVisualPrefab(string modelPath, string modelName)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (source == null) return false;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            foreach (var c in instance.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            if (instance.GetComponent<BirdVisualSettings>() == null)
                instance.AddComponent<BirdVisualSettings>();

            PrefabUtility.SaveAsPrefabAsset(instance, $"{PrefabFolder}/{modelName}.prefab");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
        return true;
    }

    /// <summary>One always-on looping flight state - birds are never idle in the air.</summary>
    private static bool CreateAnimatorController(string modelPath, string modelName)
    {
        AnimationClip flyClip = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
        {
            if (o is AnimationClip clip && !clip.legacy && !clip.name.StartsWith("__"))
            {
                flyClip = clip;
                break;
            }
        }
        if (flyClip == null)
        {
            Debug.LogWarning($"[CreateBirdVisuals] No AnimationClip in {modelPath}; skipping its controller.");
            return false;
        }

        string controllerPath = $"{AnimatorFolder}/{modelName.Replace("Flying_", "")}Animator.controller";
        // Keep the name the spawner looks for by default.
        if (modelName.IndexOf("sparrow", System.StringComparison.OrdinalIgnoreCase) >= 0)
            controllerPath = $"{AnimatorFolder}/SparrowAnimator.controller";

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine root = controller.layers[0].stateMachine;
        AnimatorState flyState = root.AddState("Fly");
        flyState.motion = flyClip;
        flyState.speed = FlapAnimationSpeed;
        flyState.writeDefaultValues = true;
        root.defaultState = flyState;
        return true;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string[] parts = folder.Split('/');
        string running = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = running + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(running, parts[i]);
            running = next;
        }
    }
}
