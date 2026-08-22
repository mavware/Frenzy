using UnityEngine;

/// <summary>
/// The look of the stylized cosmic skybox, in one place. GameManager builds a throwaway material from it
/// at runtime and the editor's Apply Stylized Skybox saves one as an asset, so the two would otherwise
/// drift apart on the next colour tweak.
/// </summary>
public static class GlobeSkybox
{
    public const string ShaderName = "Skybox/Stylized Cosmic";

    public static void Configure(Material material)
    {
        if (material == null) return;
        material.SetColor("_TintTop", new Color(0.08f, 0.05f, 0.18f, 1f));
        material.SetColor("_TintMid", new Color(0.35f, 0.15f, 0.45f, 1f));
        material.SetColor("_TintHorizon", new Color(0.7f, 0.25f, 0.6f, 1f));
        material.SetFloat("_StarDensity", 0.5f);
        material.SetFloat("_StarBrightness", 1.4f);
        material.SetFloat("_StarSize", 4f);
        material.SetFloat("_GradientSharpness", 1.5f);
    }
}
