using UnityEngine;

/// <summary>
/// Plays the NamuFX water effects at the right place, size and orientation.
///
/// Four things every spawn has to get right, none of which the prefabs do for themselves:
/// <list type="bullet">
/// <item><b>Orientation.</b> The effects are authored for a flat world and throw water along their local
/// +Y. On a globe "up" is the radial direction, so a spawn that is not rotated onto the local surface
/// normal fires its splash sideways.</item>
/// <item><b>Scale.</b> The package ranges from 0.3-unit bubbles to 15-unit explosions against fish about
/// 3 units long, so each entry carries its own multiplier and is scaled again by the creature.</item>
/// <item><b>Cleanup.</b> None of the prefabs carry a self-destruct, so a one-shot would strand a dead
/// GameObject on every eaten fish. Each spawn is destroyed once its own longest system has finished.</item>
/// <item><b>Simulation space.</b> Every system in the package simulates in Local space. That is wrong for
/// anything parented to a moving fish - the particles would ride along with it instead of being left
/// behind - so attached loops are switched to World.</item>
/// </list>
/// </summary>
public static class WaterFX
{
    private static WaterFXConfig _config;
    private static bool _looked;

    // Domain reload can be disabled in the editor, which would carry a stale config (or a stale "already
    // looked and found nothing") across a play session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _config = null;
        _looked = false;
    }

    public static WaterFXConfig Config
    {
        get
        {
            if (_looked) return _config;
            _looked = true;
            _config = WaterFXConfig.Load();
            if (_config == null)
                Debug.LogWarning("[WaterFX] No WaterFXConfig in Resources - run Tools > Frenzy World > "
                    + "Setup Water FX. Water effects are skipped until then.");
            return _config;
        }
    }

    /// <summary>
    /// Fire a one-shot at a point on the globe. <paramref name="radialUp"/> is the surface normal there,
    /// which the effect is tipped onto. <paramref name="sizeBasis"/> scales it with the creature, so a
    /// guppy and a boss do not splash identically.
    /// </summary>
    public static void PlayOneShot(WaterFXConfig.Entry entry, Vector3 position, Vector3 radialUp,
        float sizeBasis = 1f)
    {
        if (entry == null || entry.prefab == null) return;

        Vector3 up = radialUp.sqrMagnitude > 0.001f ? radialUp.normalized : Vector3.up;
        Vector3 spawnAt = position + up * (entry.surfaceLift * Mathf.Max(0.01f, sizeBasis));

        // The prefabs throw water along +Y; tip that onto the globe's own up at this point.
        GameObject go = Object.Instantiate(entry.prefab, spawnAt, Quaternion.FromToRotation(Vector3.up, up));
        go.transform.localScale *= Mathf.Max(0.001f, entry.scale * sizeBasis);

        Object.Destroy(go, LifetimeOf(go));
    }

    /// <summary>
    /// Attach a looping effect to a fish and hand back its system, so the caller can start and stop it
    /// without creating and destroying objects every time the fish pauses.
    ///
    /// Parented, so it inherits the fish's tier scale for free - which is why there is no size basis here.
    /// </summary>
    public static ParticleSystem AttachLoop(WaterFXConfig.Entry entry, Transform parent,
        Vector3 localPosition, float riseSpeed, float rate)
    {
        if (entry == null || entry.prefab == null || parent == null) return null;

        GameObject go = Object.Instantiate(entry.prefab, parent);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * Mathf.Max(0.001f, entry.scale);

        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) return null;

        ParticleSystem.MainModule main = ps.main;
        // The whole point of a trail: particles must stay where they were shed, not ride the fish.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = riseSpeed;

        // The prefab emits in periodic bursts at rate 0, which reads as puffs. A trail wants a steady
        // stream, so the bursts are cleared and a continuous rate takes over.
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        emission.rateOverTime = rate;

        return ps;
    }

    /// <summary>
    /// How long until every system in an effect has finished: the slowest duration plus the longest a
    /// particle from it can live, with a margin. Read off the prefab rather than configured, so retuning
    /// an effect inside the package cannot leave it being destroyed mid-play.
    /// </summary>
    private static float LifetimeOf(GameObject go)
    {
        float longest = 0f;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            longest = Mathf.Max(longest, main.duration + main.startLifetime.constantMax);
        }
        return longest > 0f ? longest + 0.5f : 3f;
    }
}
