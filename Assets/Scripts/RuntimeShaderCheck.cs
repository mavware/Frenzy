using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Warns at startup if a shader the game resolves by name is not in the build.
///
/// Four shaders are only ever reached through <c>Shader.Find</c>, and a player build strips any shader
/// nothing references directly - so a lookup that works in the editor can come back null in a build. That
/// cost a level once already: the overworld built a Material from a null shader, the coroutine drawing the
/// level chain died on its first frame, and eating the boss looked like nothing happening at all.
///
/// The fix is Graphics Settings > Always Included Shaders, which is easy to leave behind when a shader is
/// renamed or added. This makes that mistake announce itself in the player log on the first frame instead
/// of surfacing as a dead coroutine somewhere much later.
/// </summary>
public static class RuntimeShaderCheck
{
    /// <summary>Every shader name passed to Shader.Find anywhere in the runtime code.</summary>
    private static readonly string[] RequiredShaders =
    {
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Lit",
        RuntimeGlobeSceneAssets.OceanWaterShader,
        // RuntimeGlobeSceneAssets.AtmosphereShader,   // rim scatter is disabled - see GlobeSceneBuilder
        GlobeSkybox.ShaderName,
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Verify()
    {
        List<string> missing = null;
        foreach (string name in RequiredShaders)
        {
            if (Shader.Find(name) != null) continue;
            missing ??= new List<string>();
            missing.Add(name);
        }

        if (missing == null)
        {
            Debug.Log("[ShaderCheck] all " + RequiredShaders.Length + " runtime-resolved shaders present");
            return;
        }

        Debug.LogWarning("[ShaderCheck] missing from this build: " + string.Join(", ", missing)
            + " - add them to Project Settings > Graphics > Always Included Shaders, or anything that "
            + "resolves them with Shader.Find will get null.");
    }
}
