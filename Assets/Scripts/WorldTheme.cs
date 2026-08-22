using UnityEngine;

/// <summary>
/// The look of one level: its water, its sky, its seabed, its sun, and the two tints that keep the
/// size hierarchy readable against all of it.
///
/// A plain class in code rather than a ScriptableObject asset, for the reason <see cref="UITheme"/>
/// gives: the scene exists in two parallel forms (authored in FrenzyWorld.unity, rebuilt by
/// <see cref="GlobeSceneBuilder"/> at runtime), so anything that needs an asset reference wired in
/// works in one and silently not the other.
/// </summary>
public sealed class WorldTheme
{
    /// <summary>Shown on the level-start banner, so a level reads as a place.</summary>
    public string name = "";

    // ---- Sky: the seven properties of Skybox/Stylized Cosmic ----------------------------------

    /// <summary>Zenith colour, straight up.</summary>
    public Color skyTop;
    /// <summary>Mid-sky. Never seen pure - the shader blends it toward skyTop on the way up.</summary>
    public Color skyMid;
    /// <summary>
    /// Horizon colour, and the flat fill for the ENTIRE lower hemisphere: the shader clamps its
    /// gradient with saturate(dir.y), so everything below the horizon is this one colour. It is the
    /// backdrop behind the bottom half of the screen, where the HUD sits - keep it fairly dark.
    /// </summary>
    public Color skyHorizon;
    /// <summary>
    /// Stars per layer. Also the only lever on star *placement*: the shader hashes a cell grid with
    /// no seed, so changing the density is what reshuffles the constellation rather than recolouring
    /// the same one.
    /// </summary>
    public float starDensity;
    public float starBrightness;
    public float starSize;
    /// <summary>Exponent on the gradient. High values squeeze skyTop into a small cap overhead.</summary>
    public float gradientSharpness;

    // ---- Water: Shader Graphs/WaterUnlit, as used by Assets/Materials/GlobeWater.mat ----------
    //
    // These seven are the graph's real colour inputs. The .mat also lists _TopColor, _BaseColor and
    // _FresnelColor, but the graph does not define them - they are leftovers from the vendored preset
    // and writing them does nothing. Alpha is a blend weight here, not opacity, and _HorizonColor and
    // _SurfaceFoamColor are HDR (magnitudes well above 1), so both are part of the authored value.

    public Color waterShallow;
    public Color waterDeep;
    /// <summary>HDR. The bright rim where the globe meets the sky - carries most of the "mood".</summary>
    public Color waterHorizon;
    /// <summary>HDR, alpha is the foam's blend weight.</summary>
    public Color surfaceFoam;
    public Color secondaryFoam;
    public Color intersectionFoam;
    public Color specular;

    // ---- Water: the procedural Universal Render Pipeline/Ocean Water fallback -----------------
    //
    // Only reached when GameManager has no water material assigned. Themed too, so clearing that
    // field gives a simpler-looking game rather than an unthemed one.

    /// <summary>Flat body colour. Alpha IS opacity on this shader, unlike the graph above.</summary>
    public Color fallbackWater;
    public Color causticColor;
    public float causticScale;
    public float causticSpeed;
    public float causticStrength;
    public float causticContrast;

    // ---- Ground and sun ----------------------------------------------------------------------

    /// <summary>The sphere just under the water surface.</summary>
    public Color seafloor;
    public Color lightColor;
    public float lightIntensity;
    /// <summary>Scales the ambient the skybox projects. Ambient mode is Skybox, so the sky tints it.</summary>
    public float ambientIntensity;

    // ---- Readability -------------------------------------------------------------------------

    /// <summary>Tint for anything big enough to eat the player. See <see cref="ThreatTint"/>.</summary>
    public Color dangerTint;
    /// <summary>Tint for anything the player can eat.</summary>
    public Color preyTint;
}

/// <summary>
/// The worlds, and the rules for building one that does not break the game.
///
/// THREE INVARIANTS. Break them and the level still runs, it just stops being readable:
///
/// 1. The size hierarchy is the whole game and <see cref="ThreatTint"/> is its only cue, so every
///    world carries its own dangerTint/preyTint chosen to separate against ITS water. If a world's
///    water moves toward one of those tints, move the tint, not the water.
/// 2. Keep water luminance roughly 0.10-0.45. Below it, UITheme's translucent DeepWater plates stop
///    reading as darker than the scene; above it, OverworldView's white path dots and grey-blue
///    upcoming markers disappear.
/// 3. lightIntensity * ambientIntensity should stay around 0.7 or above. The threat tints multiply
///    onto lit fish materials, and under-lighting them collapses red and green toward brown.
///
/// World 1 is exactly what the game looked like before worlds existed - its values are copied from
/// GlobeWater.mat, StylizedSkybox.mat and the scene's directional light. Retuning those assets in the
/// inspector will silently desync it.
/// </summary>
public static class WorldThemes
{
    public static readonly WorldTheme[] All =
    {
        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Cosmic Lagoon",

            skyTop = new Color(0.08f, 0.05f, 0.18f),
            skyMid = new Color(0.35f, 0.15f, 0.45f),
            skyHorizon = new Color(0.70f, 0.25f, 0.60f),
            // 2 and 1.5, not GlobeSkybox.cs's 1.4 and 4: the skybox material had drifted from the
            // code, and because the code path never ran, the material is what the game looked like.
            starDensity = 0.5f, starBrightness = 2f, starSize = 1.5f, gradientSharpness = 1.5f,

            waterShallow = new Color(0f, 0.5715f, 0.7057f, 1f),
            waterDeep = new Color(0f, 0.7515f, 0.8491f, 1f),
            waterHorizon = new Color(7.3772f, 3.6608f, 6.6577f, 1f),
            surfaceFoam = new Color(2.0927f, 1.1352f, 1.6472f, 0.4980f),
            secondaryFoam = new Color(0f, 0.0029f, 0.1925f, 0.2627f),
            intersectionFoam = new Color(1.1487f, 1.1487f, 1.1487f, 0.0549f),
            specular = new Color(1f, 1f, 1f, 0.3176f),

            fallbackWater = new Color(0.25f, 0.72f, 0.88f, 0.58f),
            causticColor = new Color(1f, 0.20f, 0.55f, 1f),
            causticScale = 1.2f, causticSpeed = 0.5f, causticStrength = 0.45f, causticContrast = 2.2f,

            seafloor = new Color(0.45f, 0.38f, 0.28f),
            lightColor = new Color(1f, 0.9569f, 0.8392f),
            lightIntensity = 1f, ambientIntensity = 1f,

            dangerTint = new Color(1f, 0.42f, 0.36f),
            preyTint = new Color(0.55f, 1f, 0.62f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Midnight Trench",

            skyTop = new Color(0.02f, 0.03f, 0.10f),
            skyMid = new Color(0.07f, 0.11f, 0.30f),
            skyHorizon = new Color(0.14f, 0.24f, 0.48f),
            starDensity = 0.85f, starBrightness = 2.2f, starSize = 1.4f, gradientSharpness = 1.8f,

            waterShallow = new Color(0.03f, 0.20f, 0.38f, 1f),
            waterDeep = new Color(0.01f, 0.09f, 0.22f, 1f),
            waterHorizon = new Color(1.60f, 3.40f, 5.20f, 1f),
            surfaceFoam = new Color(1.30f, 1.80f, 2.40f, 0.45f),
            secondaryFoam = new Color(0.02f, 0.10f, 0.22f, 0.2627f),
            intersectionFoam = new Color(0.90f, 1.00f, 1.15f, 0.0549f),
            specular = new Color(0.80f, 0.90f, 1.00f, 0.30f),

            fallbackWater = new Color(0.10f, 0.34f, 0.55f, 0.62f),
            causticColor = new Color(0.55f, 0.85f, 1f, 1f),
            causticScale = 1.0f, causticSpeed = 0.35f, causticStrength = 0.40f, causticContrast = 2.4f,

            seafloor = new Color(0.16f, 0.19f, 0.24f),
            lightColor = new Color(0.72f, 0.82f, 1f),
            lightIntensity = 0.85f, ambientIntensity = 0.90f,

            dangerTint = new Color(1f, 0.40f, 0.30f),
            preyTint = new Color(0.60f, 1f, 0.55f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Amethyst Reef",

            skyTop = new Color(0.06f, 0.02f, 0.14f),
            skyMid = new Color(0.28f, 0.09f, 0.42f),
            skyHorizon = new Color(0.44f, 0.14f, 0.52f),
            starDensity = 0.42f, starBrightness = 2.4f, starSize = 2.2f, gradientSharpness = 1.4f,

            waterShallow = new Color(0.30f, 0.16f, 0.52f, 1f),
            waterDeep = new Color(0.13f, 0.05f, 0.28f, 1f),
            waterHorizon = new Color(5.60f, 2.20f, 6.40f, 1f),
            surfaceFoam = new Color(2.20f, 1.60f, 2.60f, 0.50f),
            secondaryFoam = new Color(0.10f, 0.03f, 0.24f, 0.2627f),
            intersectionFoam = new Color(1.20f, 1.05f, 1.25f, 0.0549f),
            specular = new Color(1f, 0.94f, 1f, 0.32f),

            fallbackWater = new Color(0.42f, 0.28f, 0.72f, 0.58f),
            causticColor = new Color(1f, 0.55f, 0.95f, 1f),
            causticScale = 1.3f, causticSpeed = 0.55f, causticStrength = 0.45f, causticContrast = 2.2f,

            seafloor = new Color(0.26f, 0.20f, 0.30f),
            lightColor = new Color(0.96f, 0.86f, 1f),
            lightIntensity = 0.95f, ambientIntensity = 1.05f,

            // Amber and lime rather than red and green: red sinks into violet water, and the usual
            // prey green sits too close to this world's own cast.
            dangerTint = new Color(1f, 0.62f, 0.20f),
            preyTint = new Color(0.72f, 1f, 0.40f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Glacier Shallows",

            skyTop = new Color(0.10f, 0.18f, 0.30f),
            skyMid = new Color(0.34f, 0.52f, 0.66f),
            skyHorizon = new Color(0.55f, 0.72f, 0.82f),
            starDensity = 0.30f, starBrightness = 1.1f, starSize = 1.6f, gradientSharpness = 2.2f,

            // The ice lives in the sky. Water this pale is exactly where the overworld's grey-blue
            // upcoming markers stop reading, so it stays mid-dark - invariant 2.
            waterShallow = new Color(0.18f, 0.44f, 0.55f, 1f),
            waterDeep = new Color(0.05f, 0.20f, 0.30f, 1f),
            waterHorizon = new Color(3.60f, 5.20f, 6.00f, 1f),
            surfaceFoam = new Color(2.60f, 2.90f, 3.00f, 0.55f),
            secondaryFoam = new Color(0.10f, 0.22f, 0.28f, 0.2800f),
            intersectionFoam = new Color(1.30f, 1.35f, 1.40f, 0.0700f),
            specular = new Color(1f, 1f, 1f, 0.38f),

            fallbackWater = new Color(0.45f, 0.78f, 0.88f, 0.55f),
            causticColor = new Color(0.85f, 0.98f, 1f, 1f),
            causticScale = 1.4f, causticSpeed = 0.60f, causticStrength = 0.50f, causticContrast = 2.0f,

            seafloor = new Color(0.38f, 0.42f, 0.45f),
            lightColor = new Color(0.90f, 0.96f, 1f),
            lightIntensity = 1.15f, ambientIntensity = 1.15f,

            dangerTint = new Color(1f, 0.30f, 0.34f),
            preyTint = new Color(0.48f, 1f, 0.50f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Ember Dusk",

            skyTop = new Color(0.12f, 0.06f, 0.16f),
            skyMid = new Color(0.52f, 0.22f, 0.24f),
            // Pulled well down from the obvious sunset orange: this fills the whole lower hemisphere,
            // which is the backdrop behind the HUD.
            skyHorizon = new Color(0.62f, 0.32f, 0.20f),
            starDensity = 0.35f, starBrightness = 1.3f, starSize = 2.0f, gradientSharpness = 1.2f,

            // Warmth is carried by the sky and the sun; the water stays teal so the red danger tint
            // still separates from it - invariant 1.
            waterShallow = new Color(0.05f, 0.34f, 0.40f, 1f),
            waterDeep = new Color(0.02f, 0.15f, 0.22f, 1f),
            waterHorizon = new Color(6.40f, 3.00f, 1.60f, 1f),
            surfaceFoam = new Color(2.80f, 2.00f, 1.40f, 0.50f),
            secondaryFoam = new Color(0.06f, 0.14f, 0.18f, 0.2627f),
            intersectionFoam = new Color(1.25f, 1.10f, 0.95f, 0.0549f),
            specular = new Color(1f, 0.90f, 0.76f, 0.34f),

            fallbackWater = new Color(0.20f, 0.60f, 0.70f, 0.58f),
            causticColor = new Color(1f, 0.72f, 0.35f, 1f),
            causticScale = 1.1f, causticSpeed = 0.50f, causticStrength = 0.50f, causticContrast = 2.3f,

            seafloor = new Color(0.40f, 0.28f, 0.18f),
            // Only mildly warm. A strongly orange sun drags the prey green toward yellow-green.
            lightColor = new Color(1f, 0.80f, 0.58f),
            lightIntensity = 1.05f, ambientIntensity = 1f,

            dangerTint = new Color(1f, 0.30f, 0.42f),
            preyTint = new Color(0.55f, 1f, 0.58f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Void Bloom",

            skyTop = new Color(0.01f, 0.01f, 0.04f),
            skyMid = new Color(0.16f, 0.03f, 0.22f),
            skyHorizon = new Color(0.30f, 0.06f, 0.30f),
            // The densest, biggest starfield - this is the one that should look like deep space.
            starDensity = 1.20f, starBrightness = 2.5f, starSize = 3.0f, gradientSharpness = 2.0f,

            waterShallow = new Color(0.10f, 0.12f, 0.26f, 1f),
            waterDeep = new Color(0.02f, 0.03f, 0.10f, 1f),
            waterHorizon = new Color(4.80f, 1.20f, 4.40f, 1f),
            surfaceFoam = new Color(2.40f, 1.20f, 2.40f, 0.52f),
            secondaryFoam = new Color(0.05f, 0.02f, 0.14f, 0.2627f),
            intersectionFoam = new Color(1.15f, 0.95f, 1.20f, 0.0549f),
            specular = new Color(0.95f, 0.85f, 1f, 0.30f),

            fallbackWater = new Color(0.18f, 0.20f, 0.45f, 0.62f),
            causticColor = new Color(1f, 0.35f, 0.85f, 1f),
            causticScale = 1.5f, causticSpeed = 0.70f, causticStrength = 0.55f, causticContrast = 2.6f,

            seafloor = new Color(0.20f, 0.17f, 0.22f),
            lightColor = new Color(0.86f, 0.80f, 1f),
            // The darkest world, but 0.85 * 0.80 keeps it the right side of invariant 3.
            lightIntensity = 0.85f, ambientIntensity = 0.80f,

            dangerTint = new Color(1f, 0.45f, 0.32f),
            preyTint = new Color(0.58f, 1f, 0.52f),
        },
    };

    /// <summary>
    /// The world level N wears. One-based and wrapping, so the cycle repeats forever rather than
    /// running out - unlike FishTierConfig.GetBossEntry, which returns null past its last entry
    /// because a missing boss model can fall back to a tier visual and a missing world cannot.
    /// </summary>
    public static WorldTheme ForLevel(int level)
    {
        if (All.Length == 0) return null;
        int index = ((level - 1) % All.Length + All.Length) % All.Length;   // negative-safe
        return All[index];
    }

    /// <summary>
    /// The world the saved scene is dressed in. Setup Scene bakes this one, and it is what the editor
    /// shows, because the author-time path assigns shared material assets it must not tint.
    /// </summary>
    public static WorldTheme Authored => ForLevel(1);

    /// <summary>
    /// The world currently on screen. Set once per scene build; read per-creature by ThreatTint,
    /// which must not re-derive the level every frame.
    /// </summary>
    public static WorldTheme Current { get; private set; } = All.Length > 0 ? All[0] : null;

    public static void SetCurrent(WorldTheme theme)
    {
        if (theme != null) Current = theme;
    }

    /// <summary>
    /// Statics survive scene loads and, with domain reload off, play sessions - so put the world back
    /// to the authored one at the start of every session. Same guard the other statics here use.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = Authored;
    }

    /// <summary>
    /// Write a world's colours onto an <em>instance</em> of the AureDevGames water. Never pass a
    /// shared asset: this mutates in place, and in the editor that would rewrite GlobeWater.mat.
    ///
    /// Every write is HasProperty-guarded. The .mat carries stale properties the graph no longer
    /// defines (_TopColor, _BaseColor, _FresnelColor), and a vendored graph can change under us.
    /// </summary>
    public static void ApplyToStylizedWater(Material instance, WorldTheme theme)
    {
        if (instance == null || theme == null) return;

        SetColorIfPresent(instance, "_ShallowColor", theme.waterShallow);
        SetColorIfPresent(instance, "_DeepColor", theme.waterDeep);
        SetColorIfPresent(instance, "_HorizonColor", theme.waterHorizon);
        SetColorIfPresent(instance, "_SurfaceFoamColor", theme.surfaceFoam);
        SetColorIfPresent(instance, "_SecondaryFoamColor", theme.secondaryFoam);
        SetColorIfPresent(instance, "_IntersectionFoamColor", theme.intersectionFoam);
        SetColorIfPresent(instance, "_SpecularColor", theme.specular);
    }

    /// <summary>Write a world onto a Universal Render Pipeline/Ocean Water material.</summary>
    public static void ApplyToProceduralWater(Material material, WorldTheme theme)
    {
        if (material == null || theme == null) return;

        SetColorIfPresent(material, "_BaseColor", theme.fallbackWater);
        SetColorIfPresent(material, "_CausticColor", theme.causticColor);
        SetFloatIfPresent(material, "_CausticScale", theme.causticScale);
        SetFloatIfPresent(material, "_CausticSpeed", theme.causticSpeed);
        SetFloatIfPresent(material, "_CausticStrength", theme.causticStrength);
        SetFloatIfPresent(material, "_CausticContrast", theme.causticContrast);
    }

    private static void SetColorIfPresent(Material material, string property, Color value)
    {
        if (material.HasProperty(property)) material.SetColor(property, value);
    }

    private static void SetFloatIfPresent(Material material, string property, float value)
    {
        if (material.HasProperty(property)) material.SetFloat(property, value);
    }
}
