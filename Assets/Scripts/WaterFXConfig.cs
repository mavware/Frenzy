using UnityEngine;

/// <summary>
/// Which NamuFX prefab plays for each moment, and how it is tuned to this game.
///
/// A ScriptableObject in Resources for the same reason <see cref="FishTierConfig"/> is one: the effect
/// prefabs live under Assets/NamuFX, which runtime code cannot reach by path, and the scene exists in
/// two parallel forms so a serialized reference on a scene object would work in only one of them. Built
/// by Tools > Frenzy World > Setup Water FX.
///
/// The per-entry scales are not optional polish. The package authors its effects at wildly different
/// sizes - the trail's bubbles are 0.3 units across and the boss explosion's are 15 - against fish about
/// 3 units long, so a single global multiplier cannot serve them all.
/// </summary>
[CreateAssetMenu(fileName = "WaterFXConfig", menuName = "Frenzy World/Water FX Config")]
public class WaterFXConfig : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public GameObject prefab;
        [Tooltip("Multiplier on the prefab's own scale, to bring it into proportion with the fish.")]
        public float scale = 1f;
        [Tooltip("Lift off the surface, in body radii, so the effect is not half-buried in the water.")]
        public float surfaceLift;
    }

    // Every default below is sized against one measurement: the gameplay camera sits ~61 units from the
    // player, which is 15 pixels per world unit at 1080p and makes the whole fish about 47 pixels tall.
    // The package authors its effects for a close-up demo scene, so at their shipped sizes the trail was
    // 12 pixels of translucent bubble and an eaten small fish was 5 - present, correct, and invisible.

    [Header("Swim trail (looping, parented to the fish)")]
    public Entry swimTrail = new Entry { scale = 3f };
    [Tooltip("Bubbles per second. The prefab ships at 0 - it emits in periodic bursts, which reads as "
        + "puffs rather than a trail - so a continuous rate is set instead.")]
    public float trailRate = 16f;
    [Tooltip("How fast bubbles leave the fish. The prefab ships at 10 units/s, which on a 60-unit globe "
        + "throws them most of the way to the sky before they expire.")]
    public float trailRiseSpeed = 2.2f;
    [Tooltip("How far behind the fish the trail is anchored, in body radii.")]
    public float trailBehind = 0.75f;

    [Header("Ripple wake (quads laid on the water behind the player)")]
    [Tooltip("Turns the surface wake off without unpicking any of it. Off for now; the tuning below is "
        + "kept exactly as it was, so ticking this puts the wake back as it looked.")]
    public bool wakeEnabled;
    [Tooltip("Material using Frenzy World/Ripple Wake. Created by Setup Water FX; referenced rather than "
        + "resolved with Shader.Find, so it needs no Always Included Shaders entry to survive a build.")]
    public Material rippleWakeMaterial;
    [Tooltip("Seconds between rings. Expanding circles shed along a path form a V on their own, so this "
        + "spacing is what decides how tight that V reads.")]
    public float wakeInterval = 0.11f;
    [Tooltip("Ring quad size in body radii - how wide the ripple grows before it expires.")]
    public float wakeSize = 7f;
    [Tooltip("Seconds a ring takes to expand and fade. Interval x life is how many rings are alive at "
        + "once, so raising this eats pool slots: at 0.11s spacing this needs 40 of the 48 available.")]
    public float wakeLife = 4.3f;
    [Tooltip("Height above the water surface, in world units. Enough to avoid z-fighting with the globe, "
        + "small enough that the ring does not read as floating above it.")]
    public float wakeLift = 0.12f;
    [Tooltip("How far behind the fish a ring is shed, in body radii.")]
    public float wakeBehind = 0.9f;
    [Tooltip("Peak opacity of the foam ring. Judged against the gameplay camera at 61 units, not against "
        + "a close-up: at 0.55 the wake was legible in a scene view and nearly gone in play.")]
    [Range(0f, 1f)] public float wakeOpacity = 1f;
    [Tooltip("Thickness of the ring band, as a fraction of the quad. Past about 0.2 the rings blur into "
        + "a formless haze indistinguishable from the globe's own foam veins; below about 0.15 they read "
        + "as distinct ripples.")]
    [Range(0.01f, 1f)] public float wakeRingWidth = 0.13f;
    [Tooltip("How hard the ring's edge is. 0 is razor sharp (still antialiased to a pixel), 1 fades it "
        + "across the whole band. This is the fuzziness control: the ring's width sets how thick the "
        + "band is, this sets whether it has an edge at all.")]
    [Range(0f, 1f)] public float wakeSoftness = 0.15f;
    [Tooltip("Strength of a second ring chasing the first in. Fills the gaps between arcs, so it adds "
        + "body to the wake; turn it down towards zero if the trail reads as mush rather than as ripples.")]
    [Range(0f, 1f)] public float wakeTrailingRing = 0.8f;
    [Tooltip("Radius a ring starts at, as a fraction of the quad. Near zero a newborn ripple is a filled "
        + "disc rather than a ring, and those discs stack into a solid cone right behind the fish - which "
        + "gives the wake a dense head. Raise it towards 0.2 to open that head out into separate arcs.")]
    [Range(0f, 0.9f)] public float wakeMinRadius = 0.04f;
    [Tooltip("How far the foam colour is pulled towards white. Some is needed - the raw theme foam reads "
        + "as dye - but too much and the wake vanishes into the white foam network it sits on.")]
    [Range(0f, 1f)] public float wakeWhiteness = 0.91f;
    [Tooltip("Most rings alive at once. Interval x life decides how many are actually needed.")]
    public int wakePoolSize = 48;

    [Header("One-shots")]
    [Tooltip("An ordinary fish or bird is eaten.")]
    public Entry eaten = new Entry { scale = 5f };
    [Tooltip("The level's boss goes. Deliberately far bigger than an ordinary meal.")]
    public Entry bossEaten = new Entry { scale = 0.8f };
    [Tooltip("Leaving the water on a jump.")]
    public Entry jumpOff = new Entry { scale = 0.6f, surfaceLift = 0.1f };
    [Tooltip("Coming back down. Reads heavier than the take-off.")]
    public Entry land = new Entry { scale = 4f, surfaceLift = 0.2f };

    /// <summary>The one instance, loaded by name the way FishTierConfig is.</summary>
    public static WaterFXConfig Load() => Resources.Load<WaterFXConfig>("WaterFXConfig");
}
