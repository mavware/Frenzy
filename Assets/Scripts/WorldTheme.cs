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

    /// <summary>
    /// How many levels are played on this globe before the journey leaves for the next one. Per-world
    /// rather than a global constant, so a first globe can be a short introduction and a later one can
    /// outstay its welcome on purpose.
    /// </summary>
    public int levelCount = 5;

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

    /// <summary>
    /// Strength of the atmosphere glow at the globe's limb. Defaults to 1 so every world gets it without
    /// fifteen edits; the colour is derived from waterHorizon and lightColor rather than declared, since
    /// waterHorizon already means "the bright rim where the globe meets the sky".
    /// </summary>
    public float rimIntensity = 1f;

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
            levelCount = 4,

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
            levelCount = 5,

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
            name = "Vaporwave Vice",
            levelCount = 5,

            // The gradient nobody sees, and the purple that is actually the backdrop.
            skyTop = new Color(0.06f, 0.02f, 0.18f),
            skyMid = new Color(0.22f, 0.06f, 0.34f),
            skyHorizon = new Color(0.28f, 0.08f, 0.36f),
            // Dense small stars, so the void behind reads as a grid of pinpricks rather than a night sky.
            starDensity = 1.05f, starBrightness = 2.4f, starSize = 1.3f, gradientSharpness = 1.8f,

            // Hot pink veins over teal, not the cyan-on-magenta Cosmic Lagoon already does - the point of
            // this one is the pink.
            waterShallow = new Color(0.05f, 0.26f, 0.30f, 1f),
            waterDeep = new Color(0.02f, 0.10f, 0.14f, 1f),
            waterHorizon = new Color(6.60f, 1.60f, 5.20f, 1f),
            surfaceFoam = new Color(3.00f, 0.70f, 2.20f, 0.54f),
            secondaryFoam = new Color(0.04f, 0.12f, 0.16f, 0.2627f),
            intersectionFoam = new Color(1.30f, 0.75f, 1.20f, 0.0549f),
            specular = new Color(1f, 0.86f, 0.98f, 0.34f),

            fallbackWater = new Color(0.10f, 0.36f, 0.44f, 0.60f),
            causticColor = new Color(1f, 0.24f, 0.76f, 1f),
            causticScale = 1.5f, causticSpeed = 0.60f, causticStrength = 0.55f, causticContrast = 2.5f,

            seafloor = new Color(0.22f, 0.14f, 0.26f),
            lightColor = new Color(1f, 0.82f, 0.95f),
            lightIntensity = 1f, ambientIntensity = 0.95f,

            // Pink and teal are both spoken for, so the size cues go amber and lime.
            dangerTint = new Color(1f, 0.55f, 0.15f),
            preyTint = new Color(0.65f, 1f, 0.35f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Glacier Shallows",
            levelCount = 5,

            skyTop = new Color(0.05f, 0.11f, 0.20f),
            skyMid = new Color(0.18f, 0.32f, 0.46f),
            skyHorizon = new Color(0.28f, 0.44f, 0.56f),
            starDensity = 0.30f, starBrightness = 1.4f, starSize = 1.8f, gradientSharpness = 2.2f,

            // The ice lives in the sky. Water this pale is exactly where the overworld's grey-blue
            // upcoming markers stop reading, so it stays mid-dark - invariant 2.
            waterShallow = new Color(0.12f, 0.34f, 0.46f, 1f),
            waterDeep = new Color(0.03f, 0.14f, 0.24f, 1f),
            waterHorizon = new Color(3.60f, 5.20f, 6.00f, 1f),
            // Was near-white at 2.6/2.9/3.0, which swallowed the water it was supposed to sit on.
            surfaceFoam = new Color(1.90f, 2.20f, 2.40f, 0.48f),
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
            name = "Miami Sunset",
            levelCount = 6,

            skyTop = new Color(0.03f, 0.14f, 0.20f),
            skyMid = new Color(0.52f, 0.26f, 0.24f),
            skyHorizon = new Color(0.58f, 0.30f, 0.22f),
            starDensity = 0.32f, starBrightness = 1.4f, starSize = 2.2f, gradientSharpness = 1.3f,

            // Bright teal under cream foam, against a coral sky - the whole palette in two colours.
            waterShallow = new Color(0.06f, 0.36f, 0.42f, 1f),
            waterDeep = new Color(0.02f, 0.16f, 0.22f, 1f),
            waterHorizon = new Color(6.80f, 3.40f, 2.00f, 1f),
            // Aqua, not cream. The foam network covers the whole sphere, so it IS the globe's colour -
            // a cream foam over teal water renders as a grey globe, which is exactly what this world did
            // for two passes before the foam itself was tinted.
            surfaceFoam = new Color(1.20f, 2.80f, 2.90f, 0.46f),
            secondaryFoam = new Color(0.05f, 0.16f, 0.19f, 0.2627f),
            intersectionFoam = new Color(0.85f, 1.25f, 1.30f, 0.0549f),
            specular = new Color(1f, 0.94f, 0.86f, 0.34f),

            fallbackWater = new Color(0.12f, 0.50f, 0.56f, 0.58f),
            causticColor = new Color(1f, 0.68f, 0.42f, 1f),
            causticScale = 1.1f, causticSpeed = 0.45f, causticStrength = 0.50f, causticContrast = 2.2f,

            seafloor = new Color(0.36f, 0.26f, 0.20f),
            lightColor = new Color(1f, 0.88f, 0.72f),
            lightIntensity = 1.05f, ambientIntensity = 1f,

            dangerTint = new Color(1f, 0.28f, 0.34f),
            preyTint = new Color(0.60f, 1f, 0.40f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Retro CRT",
            levelCount = 5,

            // The only world with no colour in its sky at all. After eleven palettes, absence reads.
            skyTop = new Color(0f, 0f, 0.01f),
            skyMid = new Color(0.02f, 0.08f, 0.03f),
            skyHorizon = new Color(0.03f, 0.10f, 0.04f),
            starDensity = 0.30f, starBrightness = 2.2f, starSize = 1.2f, gradientSharpness = 2.4f,

            waterShallow = new Color(0.02f, 0.11f, 0.05f, 1f),
            waterDeep = new Color(0.00f, 0.04f, 0.02f, 1f),
            waterHorizon = new Color(0.60f, 6.40f, 1.20f, 1f),
            surfaceFoam = new Color(0.50f, 3.00f, 0.80f, 0.58f),
            secondaryFoam = new Color(0.01f, 0.07f, 0.03f, 0.2627f),
            intersectionFoam = new Color(0.60f, 1.35f, 0.70f, 0.0700f),
            specular = new Color(0.78f, 1f, 0.82f, 0.36f),

            fallbackWater = new Color(0.04f, 0.20f, 0.08f, 0.64f),
            causticColor = new Color(0.40f, 1f, 0.50f, 1f),
            causticScale = 1.7f, causticSpeed = 0.80f, causticStrength = 0.60f, causticContrast = 2.9f,

            seafloor = new Color(0.08f, 0.14f, 0.09f),
            lightColor = new Color(0.85f, 1f, 0.88f),
            lightIntensity = 0.95f, ambientIntensity = 0.85f,

            // Green is the world here, so prey cannot be green. Amber against cyan instead.
            dangerTint = new Color(1f, 0.60f, 0.15f),
            preyTint = new Color(0.35f, 0.90f, 1f),
        },

        // ---------------------------------------------------------------------------------------
        // The six below are built on contrast rather than a single hue: each sky draws its three
        // stops from different families, and each water sets its foam veins against the body colour
        // instead of a lighter shade of it. The foam network covers the whole globe, so it is the
        // loudest colour on screen - the threat tints are chosen against IT, not just the water.
        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Copper Reef",
            levelCount = 5,

            // Cold dark teal, with the warmth all on the globe. The obvious reading - copper veins under
            // a burnt-orange sky - put the same hue on both and the globe disappeared into its backdrop.
            // The foam network covers the whole sphere, so surfaceFoam IS the globe's colour; the sky has
            // to oppose that, not match the water body underneath it.
            skyTop = new Color(0.01f, 0.05f, 0.09f),
            skyMid = new Color(0.03f, 0.15f, 0.21f),
            skyHorizon = new Color(0.05f, 0.19f, 0.25f),
            starDensity = 0.55f, starBrightness = 1.8f, starSize = 2.4f, gradientSharpness = 1.3f,

            waterShallow = new Color(0.03f, 0.30f, 0.32f, 1f),
            waterDeep = new Color(0.01f, 0.13f, 0.16f, 1f),
            waterHorizon = new Color(6.80f, 3.20f, 1.10f, 1f),
            // Copper veins on teal - the strongest contrast in the set.
            surfaceFoam = new Color(3.00f, 1.35f, 0.45f, 0.52f),
            secondaryFoam = new Color(0.05f, 0.16f, 0.17f, 0.2627f),
            intersectionFoam = new Color(1.30f, 0.90f, 0.55f, 0.0549f),
            specular = new Color(1f, 0.92f, 0.78f, 0.34f),

            fallbackWater = new Color(0.08f, 0.42f, 0.44f, 0.60f),
            causticColor = new Color(1f, 0.58f, 0.18f, 1f),
            causticScale = 1.1f, causticSpeed = 0.45f, causticStrength = 0.55f, causticContrast = 2.4f,

            seafloor = new Color(0.34f, 0.24f, 0.16f),
            lightColor = new Color(1f, 0.88f, 0.72f),
            lightIntensity = 1.05f, ambientIntensity = 0.95f,

            // Neither red nor green would survive orange foam on teal water; violet and spring green
            // sit outside both.
            dangerTint = new Color(0.95f, 0.32f, 1f),
            preyTint = new Color(0.52f, 1f, 0.60f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Ultraviolet",
            levelCount = 6,

            // Black to violet to acid cyan - the horizon is the opposite end of the wheel from the mid.
            skyTop = new Color(0.01f, 0.00f, 0.05f),
            skyMid = new Color(0.26f, 0.05f, 0.44f),
            skyHorizon = new Color(0.10f, 0.42f, 0.48f),
            starDensity = 0.70f, starBrightness = 2.3f, starSize = 2.0f, gradientSharpness = 1.6f,

            waterShallow = new Color(0.10f, 0.08f, 0.34f, 1f),
            waterDeep = new Color(0.03f, 0.02f, 0.14f, 1f),
            waterHorizon = new Color(3.20f, 1.00f, 6.80f, 1f),
            // Hot magenta on deep indigo.
            surfaceFoam = new Color(3.00f, 0.70f, 2.30f, 0.54f),
            secondaryFoam = new Color(0.06f, 0.03f, 0.20f, 0.2627f),
            intersectionFoam = new Color(1.30f, 0.70f, 1.25f, 0.0549f),
            specular = new Color(1f, 0.86f, 1f, 0.32f),

            fallbackWater = new Color(0.16f, 0.14f, 0.52f, 0.60f),
            causticColor = new Color(1f, 0.25f, 0.80f, 1f),
            causticScale = 1.4f, causticSpeed = 0.60f, causticStrength = 0.55f, causticContrast = 2.5f,

            seafloor = new Color(0.20f, 0.16f, 0.30f),
            lightColor = new Color(0.84f, 0.82f, 1f),
            lightIntensity = 1f, ambientIntensity = 0.85f,

            dangerTint = new Color(1f, 0.52f, 0.16f),
            preyTint = new Color(0.62f, 1f, 0.44f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Sulphur Springs",
            levelCount = 5,

            // The sky is deep violet, not the gold this started as. skyHorizon fills the whole lower
            // hemisphere and the camera looks down at the globe, so this colour IS the backdrop - a gold
            // sky behind gold veins made the globe vanish into it.
            skyTop = new Color(0.06f, 0.01f, 0.10f),
            skyMid = new Color(0.18f, 0.08f, 0.26f),
            skyHorizon = new Color(0.24f, 0.09f, 0.32f),
            starDensity = 0.38f, starBrightness = 1.6f, starSize = 2.6f, gradientSharpness = 1.3f,

            waterShallow = new Color(0.10f, 0.16f, 0.30f, 1f),
            waterDeep = new Color(0.03f, 0.06f, 0.14f, 1f),
            waterHorizon = new Color(6.20f, 5.40f, 1.20f, 1f),
            // Sulphur yellow on cold slate.
            surfaceFoam = new Color(3.00f, 2.60f, 0.60f, 0.50f),
            secondaryFoam = new Color(0.06f, 0.08f, 0.16f, 0.2627f),
            intersectionFoam = new Color(1.30f, 1.20f, 0.70f, 0.0549f),
            specular = new Color(1f, 0.98f, 0.82f, 0.32f),

            fallbackWater = new Color(0.14f, 0.24f, 0.44f, 0.60f),
            causticColor = new Color(1f, 0.92f, 0.30f, 1f),
            causticScale = 1.2f, causticSpeed = 0.50f, causticStrength = 0.55f, causticContrast = 2.6f,

            seafloor = new Color(0.30f, 0.26f, 0.14f),
            lightColor = new Color(1f, 0.96f, 0.80f),
            lightIntensity = 1.05f, ambientIntensity = 0.95f,

            // Prey green is out - the foam is already yellow-green. Cyan carries it instead.
            dangerTint = new Color(1f, 0.28f, 0.30f),
            preyTint = new Color(0.35f, 0.95f, 1f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Bubblegum",
            levelCount = 5,

            skyTop = new Color(0.30f, 0.22f, 0.44f),
            skyMid = new Color(0.66f, 0.38f, 0.54f),
            skyHorizon = new Color(0.62f, 0.36f, 0.48f),
            starDensity = 0.28f, starBrightness = 1.2f, starSize = 2.0f, gradientSharpness = 1.6f,

            // The one genuinely high-key world. Held just under the luminance ceiling so the overworld's
            // path dots and the UI plates still read against it.
            waterShallow = new Color(0.22f, 0.44f, 0.38f, 1f),
            waterDeep = new Color(0.08f, 0.22f, 0.20f, 1f),
            waterHorizon = new Color(5.60f, 4.40f, 6.00f, 1f),
            surfaceFoam = new Color(1.70f, 2.90f, 2.40f, 0.46f),
            secondaryFoam = new Color(0.10f, 0.20f, 0.18f, 0.2627f),
            intersectionFoam = new Color(1.00f, 1.30f, 1.15f, 0.0549f),
            specular = new Color(1f, 0.98f, 0.96f, 0.36f),

            fallbackWater = new Color(0.34f, 0.62f, 0.56f, 0.56f),
            causticColor = new Color(1f, 0.80f, 0.90f, 1f),
            causticScale = 1.2f, causticSpeed = 0.40f, causticStrength = 0.45f, causticContrast = 2.0f,

            seafloor = new Color(0.40f, 0.34f, 0.36f),
            lightColor = new Color(1f, 0.96f, 0.92f),
            lightIntensity = 1.15f, ambientIntensity = 1.10f,

            // A pale world needs dark, saturated cues - the usual bright pair would wash straight out.
            dangerTint = new Color(0.95f, 0.15f, 0.25f),
            preyTint = new Color(0.30f, 0.35f, 1f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Toxic Bloom",
            levelCount = 6,

            skyTop = new Color(0.03f, 0.04f, 0.02f),
            skyMid = new Color(0.13f, 0.14f, 0.05f),
            skyHorizon = new Color(0.16f, 0.18f, 0.05f),
            starDensity = 0.45f, starBrightness = 1.2f, starSize = 1.6f, gradientSharpness = 1.5f,

            waterShallow = new Color(0.09f, 0.10f, 0.07f, 1f),
            waterDeep = new Color(0.03f, 0.04f, 0.02f, 1f),
            waterHorizon = new Color(4.40f, 6.00f, 0.90f, 1f),
            surfaceFoam = new Color(2.40f, 3.00f, 0.40f, 0.56f),
            secondaryFoam = new Color(0.06f, 0.07f, 0.03f, 0.2627f),
            intersectionFoam = new Color(1.20f, 1.35f, 0.55f, 0.0700f),
            specular = new Color(0.96f, 1f, 0.74f, 0.34f),

            fallbackWater = new Color(0.16f, 0.20f, 0.08f, 0.62f),
            causticColor = new Color(0.85f, 1f, 0.20f, 1f),
            causticScale = 1.4f, causticSpeed = 0.65f, causticStrength = 0.58f, causticContrast = 2.7f,

            seafloor = new Color(0.18f, 0.18f, 0.10f),
            lightColor = new Color(0.92f, 1f, 0.80f),
            lightIntensity = 0.95f, ambientIntensity = 0.90f,

            dangerTint = new Color(1f, 0.20f, 0.70f),
            preyTint = new Color(0.30f, 0.90f, 1f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Blood Eclipse",
            levelCount = 6,

            skyTop = new Color(0.03f, 0.01f, 0.01f),
            skyMid = new Color(0.24f, 0.05f, 0.05f),
            skyHorizon = new Color(0.34f, 0.07f, 0.07f),
            starDensity = 0.35f, starBrightness = 1.1f, starSize = 1.8f, gradientSharpness = 1.7f,

            // Ash rather than a saturated body - the only desaturated globe in the set, which is what
            // makes the molten veins read as heat rather than as another colour scheme.
            waterShallow = new Color(0.20f, 0.19f, 0.19f, 1f),
            waterDeep = new Color(0.07f, 0.06f, 0.06f, 1f),
            waterHorizon = new Color(6.80f, 2.20f, 0.80f, 1f),
            surfaceFoam = new Color(2.40f, 1.15f, 0.30f, 0.44f),
            secondaryFoam = new Color(0.10f, 0.08f, 0.08f, 0.2627f),
            intersectionFoam = new Color(1.15f, 0.85f, 0.60f, 0.0549f),
            specular = new Color(1f, 0.90f, 0.82f, 0.32f),

            fallbackWater = new Color(0.28f, 0.22f, 0.22f, 0.60f),
            causticColor = new Color(1f, 0.45f, 0.15f, 1f),
            causticScale = 1.3f, causticSpeed = 0.55f, causticStrength = 0.55f, causticContrast = 2.6f,

            seafloor = new Color(0.22f, 0.18f, 0.16f),
            lightColor = new Color(1f, 0.80f, 0.75f),
            lightIntensity = 0.95f, ambientIntensity = 0.85f,

            // Red and orange are the world, so the cues go violet against spring green.
            dangerTint = new Color(0.85f, 0.35f, 1f),
            preyTint = new Color(0.35f, 1f, 0.75f),
        },
        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Solar Flare",
            levelCount = 5,

            // Red rather than ochre, so this does not land in the same place as Bone Reef - which is also
            // a pale globe on a warm sky, and was near-indistinguishable until this went redder and the
            // foam went incandescent yellow.
            skyTop = new Color(0.08f, 0.01f, 0.00f),
            skyMid = new Color(0.42f, 0.09f, 0.01f),
            skyHorizon = new Color(0.54f, 0.13f, 0.02f),
            // The glare washes the sky out - almost nothing survives it.
            starDensity = 0.25f, starBrightness = 0.9f, starSize = 1.6f, gradientSharpness = 1.4f,

            // The one world where a near-white foam is the intent rather than a mistake: white-hot, with
            // molten orange showing through the cells.
            waterShallow = new Color(0.58f, 0.32f, 0.06f, 1f),
            waterDeep = new Color(0.28f, 0.12f, 0.02f, 1f),
            waterHorizon = new Color(7.60f, 4.40f, 0.90f, 1f),
            // Incandescent, not chalk: the yellow is what makes this read as heat rather than as bone.
            surfaceFoam = new Color(3.00f, 2.70f, 1.30f, 0.58f),
            secondaryFoam = new Color(0.22f, 0.12f, 0.04f, 0.2627f),
            intersectionFoam = new Color(1.35f, 1.25f, 1.00f, 0.0700f),
            specular = new Color(1f, 0.98f, 0.90f, 0.38f),

            fallbackWater = new Color(0.62f, 0.40f, 0.16f, 0.56f),
            causticColor = new Color(1f, 0.90f, 0.55f, 1f),
            causticScale = 1.3f, causticSpeed = 0.70f, causticStrength = 0.55f, causticContrast = 2.1f,

            seafloor = new Color(0.34f, 0.22f, 0.12f),
            lightColor = new Color(1f, 0.97f, 0.88f),
            lightIntensity = 1.25f, ambientIntensity = 1.15f,

            // White and orange are the world; the cues go violet against spring green.
            dangerTint = new Color(0.75f, 0.25f, 1f),
            preyTint = new Color(0.30f, 1f, 0.55f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Aurora",
            levelCount = 5,

            // Deep blue backdrop, so the green globe is the only green on screen.
            skyTop = new Color(0.01f, 0.02f, 0.09f),
            skyMid = new Color(0.04f, 0.09f, 0.26f),
            skyHorizon = new Color(0.06f, 0.10f, 0.28f),
            starDensity = 0.90f, starBrightness = 2.3f, starSize = 1.5f, gradientSharpness = 1.9f,

            waterShallow = new Color(0.04f, 0.16f, 0.24f, 1f),
            waterDeep = new Color(0.01f, 0.06f, 0.11f, 1f),
            waterHorizon = new Color(1.20f, 6.40f, 4.60f, 1f),
            surfaceFoam = new Color(0.70f, 3.00f, 2.20f, 0.54f),
            secondaryFoam = new Color(0.03f, 0.12f, 0.16f, 0.2627f),
            intersectionFoam = new Color(0.75f, 1.35f, 1.15f, 0.0700f),
            specular = new Color(0.84f, 1f, 0.94f, 0.34f),

            fallbackWater = new Color(0.08f, 0.30f, 0.40f, 0.60f),
            causticColor = new Color(0.35f, 1f, 0.70f, 1f),
            causticScale = 1.4f, causticSpeed = 0.35f, causticStrength = 0.55f, causticContrast = 2.4f,

            seafloor = new Color(0.14f, 0.20f, 0.22f),
            lightColor = new Color(0.82f, 0.95f, 1f),
            lightIntensity = 0.90f, ambientIntensity = 0.85f,

            // Green belongs to the aurora, so prey takes gold and danger takes magenta.
            dangerTint = new Color(1f, 0.18f, 0.65f),
            preyTint = new Color(1f, 0.85f, 0.30f),
        },

        // ---------------------------------------------------------------------------------------
        new WorldTheme
        {
            name = "Bone Reef",
            levelCount = 6,

            skyTop = new Color(0.10f, 0.07f, 0.04f),
            skyMid = new Color(0.40f, 0.29f, 0.11f),
            skyHorizon = new Color(0.46f, 0.34f, 0.14f),
            // Dusty air, so few stars get through.
            starDensity = 0.30f, starBrightness = 1.0f, starSize = 1.8f, gradientSharpness = 1.3f,

            // Bleached: a chalk globe against ochre. Distinct from Glacier Shallows, which is the same
            // pale globe under a cold sky - here the warmth is all in the backdrop.
            waterShallow = new Color(0.38f, 0.36f, 0.30f, 1f),
            waterDeep = new Color(0.17f, 0.16f, 0.13f, 1f),
            waterHorizon = new Color(6.20f, 5.60f, 4.40f, 1f),
            surfaceFoam = new Color(3.00f, 2.95f, 2.75f, 0.52f),
            secondaryFoam = new Color(0.18f, 0.17f, 0.15f, 0.2627f),
            intersectionFoam = new Color(1.30f, 1.28f, 1.20f, 0.0549f),
            specular = new Color(1f, 0.98f, 0.94f, 0.34f),

            fallbackWater = new Color(0.52f, 0.50f, 0.44f, 0.56f),
            causticColor = new Color(1f, 0.94f, 0.80f, 1f),
            causticScale = 1.0f, causticSpeed = 0.30f, causticStrength = 0.40f, causticContrast = 2.0f,

            seafloor = new Color(0.42f, 0.36f, 0.26f),
            lightColor = new Color(1f, 0.94f, 0.84f),
            lightIntensity = 1.10f, ambientIntensity = 1.05f,

            // A pale globe needs dark cues, the same problem Bubblegum has.
            dangerTint = new Color(0.95f, 0.15f, 0.20f),
            preyTint = new Color(0.20f, 0.70f, 1f),
        },
    };

    /// <summary>
    /// Levels in one full trip through every globe. Levels past this wrap round to the first globe again.
    /// </summary>
    public static int TotalLevelsPerCycle
    {
        get
        {
            int total = 0;
            foreach (WorldTheme t in All) total += Mathf.Max(1, t.levelCount);
            return total;
        }
    }

    /// <summary>
    /// Which globe a level is played on. A globe now holds several levels, so this walks the table
    /// accumulating level counts rather than indexing it - the counts differ per world, so there is no
    /// division that would do.
    /// </summary>
    public static int WorldIndexForLevel(int level)
    {
        if (All.Length == 0) return 0;

        int total = TotalLevelsPerCycle;
        int offset = ((level - 1) % total + total) % total;   // 0-based position in the cycle, negative-safe

        for (int i = 0; i < All.Length; i++)
        {
            int count = Mathf.Max(1, All[i].levelCount);
            if (offset < count) return i;
            offset -= count;
        }
        return All.Length - 1;   // unreachable while counts are positive
    }

    /// <summary>The world level N is played on. One-based and wrapping.</summary>
    public static WorldTheme ForLevel(int level)
    {
        return All.Length == 0 ? null : All[WorldIndexForLevel(level)];
    }

    /// <summary>Where this level sits on its own globe, 1-based: 1 is arriving, LevelCount is leaving.</summary>
    public static int LevelWithinWorld(int level)
    {
        if (All.Length == 0) return 1;

        int total = TotalLevelsPerCycle;
        int offset = ((level - 1) % total + total) % total;

        for (int i = 0; i < All.Length; i++)
        {
            int count = Mathf.Max(1, All[i].levelCount);
            if (offset < count) return offset + 1;
            offset -= count;
        }
        return 1;
    }

    /// <summary>How many levels the globe containing this level holds.</summary>
    public static int LevelsOnWorldOf(int level)
    {
        WorldTheme world = ForLevel(level);
        return world != null ? Mathf.Max(1, world.levelCount) : 1;
    }

    /// <summary>The absolute level number of the first level on this level's globe.</summary>
    public static int FirstLevelOfWorldOf(int level) => level - (LevelWithinWorld(level) - 1);

    /// <summary>True when clearing this level means leaving for the next globe.</summary>
    public static bool IsLastLevelOfWorld(int level) => LevelWithinWorld(level) == LevelsOnWorldOf(level);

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

    /// <summary>Dress the atmosphere shell in a world's light.</summary>
    public static void ApplyToAtmosphere(Material material, WorldTheme theme)
    {
        if (material == null || theme == null) return;

        // waterHorizon is HDR and can be very bright; take its hue and let _Intensity carry the strength.
        Color h = theme.waterHorizon;
        float max = Mathf.Max(h.r, Mathf.Max(h.g, h.b));
        Color rim = max > 0.001f ? new Color(h.r / max, h.g / max, h.b / max) : Color.white;

        SetColorIfPresent(material, "_RimColor", rim);
        SetColorIfPresent(material, "_SunColor", theme.lightColor);
        SetFloatIfPresent(material, "_Intensity", Mathf.Max(0f, theme.rimIntensity) * 0.95f);
        SetFloatIfPresent(material, "_RimPower", 3f);
        SetFloatIfPresent(material, "_EdgeFade", 0.6f);
        SetFloatIfPresent(material, "_SunWrap", 0.35f);
        SetFloatIfPresent(material, "_SunSharpness", 1.5f);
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
