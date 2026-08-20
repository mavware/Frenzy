using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Wires the fish FBX models in Assets/Models to real materials.
///
/// The FBXs ship with one embedded, textureless material each (all named "cvbbc", flat grey) because the
/// original asset pack kept its PNGs in a sibling "All-Texture-PNG" folder that was never copied into this
/// project. Each FBX still records the texture filename it wants, so this tool reads that name straight out
/// of the FBX bytes, finds the matching Texture2D anywhere in Assets/, builds a URP/Lit material for it in
/// Assets/Materials/Fish, and remaps the model's embedded material to it via the importer's external-object
/// map (survives reimport, and is shared between every FBX that uses the same texture atlas).
///
/// The materials it authors are also double-sided, which the FBX-embedded ones are not: the fish meshes are
/// open surfaces whose fins are single-sided sheets facing the fish's +X side, so back-face culling makes
/// tails and fins disappear when viewed from the fish's left.
///
/// Safe to run before the PNGs exist - species with no texture get a plain grey double-sided material, and
/// re-running once the PNGs land upgrades those same material assets in place. Materials are assigned at
/// import time, so nothing happens at runtime and the spawner code is untouched.
/// </summary>
public static class FishMaterialSetup
{
    private const string ModelsFolder = "Assets/Models";
    private const string MaterialFolder = "Assets/Materials/Fish";
    private static readonly string[] TextureExtensions = { ".png", ".tga", ".jpg", ".jpeg", ".psd", ".tif", ".tiff", ".bmp" };
    /// <summary>The flat grey the FBX-embedded "cvbbc" materials use, so untextured fish keep their current look.</summary>
    private static readonly Color EmbeddedGrey = new Color(0.791f, 0.791f, 0.791f, 1f);

    [MenuItem("Tools/Globe Frenzy/Apply Fish Materials")]
    public static void ApplyFishMaterials()
    {
        Run(usePlaceholderColors: false);
    }

    [MenuItem("Tools/Globe Frenzy/Apply Fish Materials (Placeholder Colors)")]
    public static void ApplyPlaceholderColors()
    {
        Run(usePlaceholderColors: true);
    }

    [MenuItem("Tools/Globe Frenzy/Clear Fish Material Remaps")]
    public static void ClearFishMaterialRemaps()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        int cleared = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                var materialKeys = importer.GetExternalObjectMap().Keys
                    .Where(k => k.type == typeof(Material)).ToList();
                if (materialKeys.Count == 0) continue;

                foreach (var key in materialKeys)
                    importer.RemoveRemap(key);
                importer.SaveAndReimport();
                cleared++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh();
        }
        Debug.Log($"[FishMaterialSetup] Cleared material remaps on {cleared} model(s). They now use their embedded FBX materials again.");
    }

    private static void Run(bool usePlaceholderColors)
    {
        string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        if (modelGuids.Length == 0)
        {
            Debug.LogWarning($"[FishMaterialSetup] No models found under {ModelsFolder}.");
            return;
        }

        Dictionary<string, string> textureIndex = BuildTextureIndex();
        EnsureFolder(MaterialFolder);
        _cutoutCache.Clear();

        var materialCache = new Dictionary<string, Material>();
        var missing = new SortedSet<string>();
        int wired = 0, skipped = 0, noTextureName = 0;

        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < modelGuids.Length; i++)
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                EditorUtility.DisplayProgressBar("Apply Fish Materials", modelPath, (float)i / modelGuids.Length);

                var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
                if (importer == null) continue;

                // The FBX records the texture it was authored against, e.g. "..\All-Texture-PNG\ClownFish1_2.png".
                string textureName = FindTextureNameInModel(modelPath);
                if (string.IsNullOrEmpty(textureName))
                {
                    noTextureName++;
                    continue;
                }

                Material material = GetOrCreateMaterial(textureName, textureIndex, usePlaceholderColors, materialCache, missing);
                if (material == null)
                {
                    skipped++;
                    continue;
                }

                if (RemapModelMaterials(importer, modelPath, material))
                    wired++;
                else
                    skipped++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        string mode = usePlaceholderColors ? "placeholder colors" : "textures";
        Debug.Log($"[FishMaterialSetup] Wired {wired} model(s) using {mode}. Skipped {skipped}. {noTextureName} model(s) had no texture reference in the FBX.");
        if (missing.Count > 0)
        {
            Debug.LogWarning(
                $"[FishMaterialSetup] {missing.Count} texture(s) referenced by the FBX files are not in this project:\n  " +
                string.Join("\n  ", missing) +
                "\nThose species got a plain double-sided material instead. Drop the PNGs anywhere under Assets/ " +
                "(e.g. Assets/Models/Textures) and run this again to upgrade the same materials in place, or use " +
                "'Apply Fish Materials (Placeholder Colors)' to give each species a distinct flat color meanwhile.");
        }
    }

    /// <summary>Map every texture filename in the project (lowercased, no extension) to its asset path.</summary>
    private static Dictionary<string, string> BuildTextureIndex()
    {
        var index = new Dictionary<string, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string key = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            // Prefer a texture the user dropped in over anything inside the vendored water package.
            if (index.TryGetValue(key, out string existing) && !existing.Contains("AureDevGames"))
                continue;
            index[key] = path;
        }
        return index;
    }

    /// <summary>
    /// Scan the FBX bytes for the texture path it was authored against and return the bare filename
    /// (no directory, no extension). Works for binary and ASCII FBX alike.
    /// </summary>
    private static string FindTextureNameInModel(string modelPath)
    {
        byte[] data;
        try { data = File.ReadAllBytes(modelPath); }
        catch { return null; }

        foreach (string ext in TextureExtensions)
        {
            int at = IndexOfAscii(data, ext, 0);
            while (at >= 0)
            {
                // Walk backwards over the filename until a separator or non-printable byte.
                int start = at;
                while (start > 0)
                {
                    byte b = data[start - 1];
                    if (b < 0x20 || b > 0x7E || b == '\\' || b == '/') break;
                    start--;
                }
                if (at - start > 0)
                    return System.Text.Encoding.ASCII.GetString(data, start, at - start);
                at = IndexOfAscii(data, ext, at + 1);
            }
        }
        return null;
    }

    private static int IndexOfAscii(byte[] data, string needle, int from)
    {
        for (int i = from; i <= data.Length - needle.Length; i++)
        {
            int j = 0;
            for (; j < needle.Length; j++)
            {
                byte b = data[i + j];
                if (b >= 'A' && b <= 'Z') b += 32; // case-insensitive
                if (b != (byte)char.ToLowerInvariant(needle[j])) break;
            }
            if (j == needle.Length) return i;
        }
        return -1;
    }

    private static Material GetOrCreateMaterial(
        string textureName,
        Dictionary<string, string> textureIndex,
        bool usePlaceholderColors,
        Dictionary<string, Material> cache,
        SortedSet<string> missing)
    {
        if (cache.TryGetValue(textureName, out Material cached))
            return cached;

        textureIndex.TryGetValue(textureName.ToLowerInvariant(), out string texturePath);
        Texture2D texture = string.IsNullOrEmpty(texturePath) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        if (texture == null)
            missing.Add(textureName + ".png");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("[FishMaterialSetup] Shader 'Universal Render Pipeline/Lit' not found.");
            return null;
        }

        string materialPath = $"{MaterialFolder}/{textureName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        bool isNew = material == null;
        if (isNew)
            material = new Material(shader);
        else if (material.shader != shader)
            material.shader = shader;

        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.25f);

        // Fins and tails are single-sided sheets (the meshes are open surfaces, ~125 boundary edges each)
        // whose normals nearly all face the fish's +X side, so back-face culling makes them vanish when
        // viewed from the fish's left. Render both faces. URP/Lit has no SV_IsFrontFace normal flip, so
        // the far side of a fin is lit by its away-facing normal - acceptable on geometry this thin.
        material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        material.doubleSidedGI = true;

        if (texture != null)
        {
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
        }
        else
        {
            material.SetTexture("_BaseMap", null);
            // Untextured: keep the grey the FBX materials already use, unless distinct colors were asked for.
            material.SetColor("_BaseColor", usePlaceholderColors ? ColorForName(textureName) : EmbeddedGrey);
        }

        // Fins are drawn on rectangular planes whose fin shape is cut out by the texture's alpha. Without
        // alpha clipping those planes render as solid blocks around the body. Only enable it where the
        // texture actually has transparent pixels - alpha testing costs early-z, so it is not free.
        SetAlphaClip(material, texture != null && TextureHasCutout(texture));

        if (isNew)
            AssetDatabase.CreateAsset(material, materialPath);
        else
            EditorUtility.SetDirty(material);

        cache[textureName] = material;
        return material;
    }

    /// <summary>Turn URP/Lit alpha clipping on or off, keeping keyword, tag and render queue consistent.</summary>
    private static void SetAlphaClip(Material material, bool enabled)
    {
        material.SetFloat("_Surface", 0f); // opaque surface type either way
        if (enabled)
        {
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else
        {
            material.SetFloat("_AlphaClip", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        }
    }

    /// <summary>
    /// True when the texture has genuinely transparent pixels (i.e. its alpha is a cutout mask rather than
    /// an unused fully-opaque channel). Decodes the source file so import settings cannot mask the answer.
    /// Also switches on alphaIsTransparency, which makes Unity bleed color into the transparent regions so
    /// mipmapped fin edges do not darken.
    /// </summary>
    private static bool TextureHasCutout(Texture2D texture)
    {
        string path = AssetDatabase.GetAssetPath(texture);
        if (_cutoutCache.TryGetValue(path, out bool cached)) return cached;

        bool cutout = false;
        try
        {
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (ImageConversion.LoadImage(probe, File.ReadAllBytes(path), false))
            {
                Color32[] pixels = probe.GetPixels32();
                // Sample a stride rather than every pixel; cutout regions are large, never single pixels.
                int stride = Mathf.Max(1, pixels.Length / 200000);
                for (int i = 0; i < pixels.Length; i += stride)
                {
                    if (pixels[i].a < 128) { cutout = true; break; }
                }
            }
            Object.DestroyImmediate(probe);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[FishMaterialSetup] Could not inspect alpha of {path}: {e.Message}");
        }

        if (cutout)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && !ti.alphaIsTransparency)
            {
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
        }

        _cutoutCache[path] = cutout;
        return cutout;
    }

    private static readonly Dictionary<string, bool> _cutoutCache = new Dictionary<string, bool>();

    /// <summary>Stable, well-spread color per species so placeholder fish are at least distinguishable.</summary>
    private static Color ColorForName(string name)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in name) hash = hash * 31 + c;
            float hue = Mathf.Abs(hash % 360) / 360f;
            return Color.HSVToRGB(hue, 0.65f, 0.9f);
        }
    }

    /// <summary>Point every material slot on the model at <paramref name="material"/> via the external-object map.</summary>
    private static bool RemapModelMaterials(ModelImporter importer, string modelPath, Material material)
    {
        // Already-remapped models no longer expose their embedded materials as sub-assets, so take the
        // identifiers from the existing map when there is one.
        var identifiers = importer.GetExternalObjectMap().Keys
            .Where(k => k.type == typeof(Material))
            .ToList();

        if (identifiers.Count == 0)
        {
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (sub is Material embedded)
                    identifiers.Add(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name));
            }
        }

        if (identifiers.Count == 0)
            return false;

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
