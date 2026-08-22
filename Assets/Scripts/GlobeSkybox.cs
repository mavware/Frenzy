using UnityEngine;

/// <summary>
/// The stylized cosmic skybox: the one place the shader's name and its seven property names live.
/// The values themselves belong to a <see cref="WorldTheme"/>, so every level can wear its own sky.
/// </summary>
public static class GlobeSkybox
{
    public const string ShaderName = "Skybox/Stylized Cosmic";

    /// <summary>Dress <paramref name="material"/> in a world's sky.</summary>
    public static void Configure(Material material, WorldTheme theme)
    {
        if (material == null) return;
        theme ??= WorldThemes.Authored;
        if (theme == null) return;

        material.SetColor("_TintTop", theme.skyTop);
        material.SetColor("_TintMid", theme.skyMid);
        material.SetColor("_TintHorizon", theme.skyHorizon);
        material.SetFloat("_StarDensity", theme.starDensity);
        material.SetFloat("_StarBrightness", theme.starBrightness);
        material.SetFloat("_StarSize", theme.starSize);
        material.SetFloat("_GradientSharpness", theme.gradientSharpness);
    }
}
