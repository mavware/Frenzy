using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tints a creature's Visual by what it means to the player right now: warm red if it can eat you, cool
/// green if you can eat it, untinted if you would just bounce off each other.
///
/// The size hierarchy is the whole game and it was invisible - two fish of adjacent tiers look identical
/// at a glance on a globe where perspective is already doing strange things to apparent size, so the only
/// way to learn which was which was to be eaten by it. The tint is deliberately light: it multiplies onto
/// the model's own colours rather than replacing them, so the fish still read as fish.
///
/// Recomputed only when the player's tier changes, which is the only thing that can flip the answer.
/// </summary>
public class ThreatTint : MonoBehaviour
{
    /// <summary>
    /// The tints come from the level's world, not from here: each one picks a danger/prey pair that
    /// separates against its own water, so the water is free to be any colour without the size
    /// hierarchy - the only thing these cues carry - going unreadable. See WorldThemes.
    /// </summary>
    private static Color DangerTint =>
        WorldThemes.Current != null ? WorldThemes.Current.dangerTint : new Color(1f, 0.42f, 0.36f);

    private static Color PreyTint =>
        WorldThemes.Current != null ? WorldThemes.Current.preyTint : new Color(0.55f, 1f, 0.62f);

    private const float DangerStrength = 0.38f;
    private const float PreyStrength = 0.22f;

    /// <summary>One material of the Visual, with the colour it had before we touched it.</summary>
    private struct Target
    {
        public Material Material;
        public Color Original;
    }

    private readonly List<Target> _targets = new List<Target>();
    private int _tier;
    private bool _tiesArePrey;
    private int _appliedPlayerTier = int.MinValue;
    private WorldTheme _appliedTheme;

    /// <summary>
    /// Start tinting <paramref name="go"/>'s Visual. <paramref name="tiesArePrey"/> follows the eating
    /// rules: the player wins ties against fish, but has to be strictly larger to catch a bird.
    /// </summary>
    public static void Attach(GameObject go, int tier, bool tiesArePrey)
    {
        if (go == null) return;
        var tint = go.GetComponent<ThreatTint>();
        if (tint == null) tint = go.AddComponent<ThreatTint>();
        tint._tier = tier;
        tint._tiesArePrey = tiesArePrey;
        tint.CollectTargets();
        tint._appliedPlayerTier = int.MinValue;   // force a re-apply against the new Visual
    }

    /// <summary>
    /// Takes material *instances* (Renderer.materials, not sharedMaterials) so tinting one fish never
    /// writes through to the material asset every fish of that species shares.
    /// </summary>
    private void CollectTargets()
    {
        _targets.Clear();
        Transform visual = transform.Find("Visual");
        if (visual == null) return;

        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.materials)
            {
                if (m == null) continue;
                _targets.Add(new Target { Material = m, Original = ReadBaseColor(m) });
            }
        }
    }

    private void LateUpdate()
    {
        int playerTier = PlayerFish.CurrentTier;
        WorldTheme theme = WorldThemes.Current;
        if (playerTier == _appliedPlayerTier && ReferenceEquals(theme, _appliedTheme)) return;
        _appliedPlayerTier = playerTier;
        _appliedTheme = theme;
        Apply(playerTier);
    }

    private void Apply(int playerTier)
    {
        Color tint = Color.white;
        if (playerTier >= 0)
        {
            if (_tier > playerTier)
                tint = Color.Lerp(Color.white, DangerTint, DangerStrength);
            else if (_tiesArePrey || _tier < playerTier)
                tint = Color.Lerp(Color.white, PreyTint, PreyStrength);
        }

        foreach (Target t in _targets)
        {
            if (t.Material == null) continue;
            Color c = t.Original * tint;
            c.a = t.Original.a;
            if (t.Material.HasProperty("_BaseColor")) t.Material.SetColor("_BaseColor", c);
            if (t.Material.HasProperty("_Color")) t.Material.SetColor("_Color", c);
        }
    }

    private static Color ReadBaseColor(Material m)
    {
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }
}
