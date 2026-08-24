using System.Collections.Generic;
using UnityEngine;

/// <summary>What the player has to do. One verb per kind of gameplay event the level can watch for.</summary>
public enum GoalVerb
{
    /// <summary>Swallow something. Pair with a target to say what.</summary>
    Eat,
    /// <summary>Land on top of something bigger and bounce off it instead of dying.</summary>
    BounceOn,
    /// <summary>Gain a size tier.</summary>
    Grow,
    /// <summary>Stay alive. Counted one second at a time, so it shares the machinery with everything else.</summary>
    Survive,
}

/// <summary>Who the verb applies to.</summary>
public enum GoalTarget
{
    /// <summary>Anything at all - matches every report of the verb.</summary>
    Any,
    /// <summary>The player. Used by verbs that are about you rather than about something else.</summary>
    Self,
    Fish,
    Bird,
    /// <summary>The level's boss. A boss is also a fish, so a "fish" goal counts it too.</summary>
    Boss,
}

/// <summary>
/// One requirement: a verb, a target, and how many times. Everything a level can ask for is expressible
/// this way, including duration - "survive 30 seconds" is thirty one-second ticks, so time needs no
/// special case anywhere in the tracker or the UI.
/// </summary>
public sealed class LevelGoal
{
    public readonly GoalVerb verb;
    public readonly GoalTarget target;
    public readonly int count;

    public LevelGoal(GoalVerb verb, GoalTarget target, int count = 1)
    {
        this.verb = verb;
        this.target = target;
        this.count = Mathf.Max(1, count);
    }

    /// <summary>A full sentence, for the level-start banner.</summary>
    public string Describe()
    {
        switch (verb)
        {
            case GoalVerb.Eat:
                switch (target)
                {
                    case GoalTarget.Boss: return count == 1 ? "Eat the boss" : $"Eat {count} bosses";
                    case GoalTarget.Bird: return count == 1 ? "Eat a bird" : $"Eat {count} birds";
                    case GoalTarget.Fish: return count == 1 ? "Eat a fish" : $"Eat {count} fish";
                    default: return $"Eat {count}";
                }
            case GoalVerb.BounceOn:
                return target == GoalTarget.Boss
                    ? $"Bounce off the boss {Plural(count, "time")}"
                    : $"Bounce off {count} bigger fish";
            case GoalVerb.Grow:
                return count == 1 ? "Grow a size" : $"Grow {count} sizes";
            case GoalVerb.Survive:
                return $"Survive {Plural(count, "second")}";
            default:
                return verb + " " + target + " x" + count;
        }
    }

    /// <summary>Two or three words, for the HUD strip where there is no room for a sentence.</summary>
    public string ShortLabel()
    {
        switch (verb)
        {
            case GoalVerb.Eat: return target == GoalTarget.Any ? "Eaten" : "Eat " + target.ToString().ToLowerInvariant();
            case GoalVerb.BounceOn: return "Bounce " + target.ToString().ToLowerInvariant();
            case GoalVerb.Grow: return "Grow";
            case GoalVerb.Survive: return "Survive";
            default: return verb.ToString();
        }
    }

    private static string Plural(int n, string word) => n == 1 ? "1 " + word : n + " " + word + "s";

    /// <summary>
    /// Does a reported event count towards this goal? Reports name the most specific target they can, and
    /// this widens: Any matches everything, and a boss also satisfies a fish goal, because it is one.
    /// </summary>
    public bool Matches(GoalVerb reportedVerb, GoalTarget reportedTarget)
    {
        if (reportedVerb != verb) return false;
        if (target == GoalTarget.Any) return true;
        if (target == reportedTarget) return true;
        return target == GoalTarget.Fish && reportedTarget == GoalTarget.Boss;
    }
}

/// <summary>
/// What each level asks of you. A static table in code, for the reason <see cref="WorldThemes"/> gives -
/// the scene exists in two parallel forms and an inspector-wired asset works in only one - and it wraps
/// past the last authored level the same way worlds and bosses do.
///
/// "Eat the boss once" is the default, which is exactly what every level did before goals existed, so a
/// level with nothing authored plays as it always has.
/// </summary>
public static class LevelGoals
{
    /// <summary>What a level asks for when it has nothing of its own: the classic boss hunt.</summary>
    public static readonly LevelGoal[] Default = { new LevelGoal(GoalVerb.Eat, GoalTarget.Boss) };

    private static readonly LevelGoal[] BossHunt = Default;

    /// <summary>
    /// The non-boss objectives, drawn from in rotation for every level that is not a globe's last. A pool
    /// rather than a per-level table because levels are no longer a fixed list - a globe can be four
    /// levels or six, and the number of globes can grow.
    /// </summary>
    private static readonly LevelGoal[][] Rotation =
    {
        new[] { new LevelGoal(GoalVerb.Eat, GoalTarget.Fish, 15) },
        new[] { new LevelGoal(GoalVerb.Grow, GoalTarget.Self, 2) },
        new[] { new LevelGoal(GoalVerb.Eat, GoalTarget.Bird, 3) },
        new[] { new LevelGoal(GoalVerb.Survive, GoalTarget.Self, 30) },
        new[] { new LevelGoal(GoalVerb.BounceOn, GoalTarget.Fish, 4) },
        new[] { new LevelGoal(GoalVerb.Eat, GoalTarget.Fish, 25) },
        new[] { new LevelGoal(GoalVerb.Grow, GoalTarget.Self, 3) },
        new[] { new LevelGoal(GoalVerb.Survive, GoalTarget.Self, 45) },
    };

    /// <summary>
    /// A globe that says exactly what its levels ask for instead of taking the rotation. Keyed by world
    /// index and read one entry per level; a level past the end of an override falls back to the
    /// rotation. The boss is still forced onto the last level, so an override cannot leave a globe
    /// without a finale.
    /// </summary>
    private static readonly Dictionary<int, LevelGoal[][]> Overrides = new Dictionary<int, LevelGoal[][]>
    {
        // World 0, Cosmic Lagoon - the opening globe, hand-written so the first levels introduce the
        // verbs in order rather than throwing a 45-second survival at someone still learning to steer.
        {
            0, new[]
            {
                new[] { new LevelGoal(GoalVerb.Eat, GoalTarget.Fish, 12) },
                new[] { new LevelGoal(GoalVerb.Grow, GoalTarget.Self, 2) },
                new[] { new LevelGoal(GoalVerb.Eat, GoalTarget.Bird, 3) },
            }
        },
    };

    /// <summary>
    /// Does this level need a boss at all? Only if something actually asks for one - a level whose goal
    /// is "grow 4 sizes" has no use for an outsized gold-marked fish nobody has to touch, and spawning
    /// one implies an objective the level does not have.
    /// </summary>
    public static bool RequiresBoss(int level)
    {
        foreach (LevelGoal goal in ForLevel(level))
            if (goal.target == GoalTarget.Boss) return true;
        return false;
    }

    /// <summary>
    /// What a level asks for.
    ///
    /// Levels belong to globes now, so this is answered in globe terms: the **last** level on a globe is
    /// always the boss - that is what earns the journey onward - and the levels before it take their
    /// objective from the rotation, offset by which globe you are on so two regions do not open with the
    /// same task. A globe can speak for itself; see <see cref="Overrides"/>.
    /// </summary>
    public static LevelGoal[] ForLevel(int level)
    {
        if (WorldThemes.IsLastLevelOfWorld(level)) return BossHunt;

        int world = WorldThemes.WorldIndexForLevel(level);
        int position = WorldThemes.LevelWithinWorld(level);   // 1-based, and never the last

        if (Overrides.TryGetValue(world, out LevelGoal[][] authored)
            && position - 1 < authored.Length
            && authored[position - 1] != null
            && authored[position - 1].Length > 0)
            return authored[position - 1];

        if (Rotation.Length == 0) return Default;
        // Offset by globe, so the second world does not open with the first world's objective.
        int index = ((world * 3 + position - 1) % Rotation.Length + Rotation.Length) % Rotation.Length;
        LevelGoal[] goals = Rotation[index];
        return goals != null && goals.Length > 0 ? goals : Default;
    }
}
