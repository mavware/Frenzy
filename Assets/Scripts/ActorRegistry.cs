using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every live <see cref="Fish"/> and <see cref="Bird"/>, kept in a list each of them adds itself to.
///
/// Eating, dying and AI steering are all distance checks with no colliders behind them, so they run over
/// "everything in the level" several times a frame. Doing that with FindObjectsByType meant a full scene
/// sweep - and a fresh array of garbage - per check: at level 1 roughly twenty scans and a thousand
/// objects allocated every frame, growing with the population formula in FishSpawner. The registry turns
/// each of those into a list walk with no allocation.
///
/// Membership is by lifetime, not by enabled state (Awake/OnDestroy, not OnEnable/OnDisable), so it
/// matches what FindObjectsByType used to return: a fish whose component is switched off - the overworld
/// does this - is still a fish you can bump into.
///
/// Entries can go null mid-frame: Destroy is deferred to the end of the frame, so a fish eaten this frame
/// is still listed. Callers null-check, exactly as they had to with the arrays.
/// </summary>
public static class ActorRegistry
{
    private static readonly List<Fish> _fish = new List<Fish>();
    private static readonly List<Bird> _birds = new List<Bird>();

    /// <summary>Every fish in the level, the player included. May contain nulls - check before use.</summary>
    public static IReadOnlyList<Fish> AllFish => _fish;

    /// <summary>Every bird in the level. May contain nulls - check before use.</summary>
    public static IReadOnlyList<Bird> AllBirds => _birds;

    /// <summary>
    /// Statics survive both scene loads and (with domain reload off) exiting play mode, so the lists are
    /// emptied at the start of every session rather than left holding destroyed objects from the last one.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _fish.Clear();
        _birds.Clear();
    }

    public static void Add(Fish fish)
    {
        if (fish != null) _fish.Add(fish);
    }

    public static void Remove(Fish fish)
    {
        _fish.Remove(fish);
    }

    public static void Add(Bird bird)
    {
        if (bird != null) _birds.Add(bird);
    }

    public static void Remove(Bird bird)
    {
        _birds.Remove(bird);
    }
}
