using System;
using UnityEngine;

/// <summary>
/// Counts a level's goals and says when they are all met - which is what ends a level now, in place of
/// the hard-wired "you ate the boss".
///
/// Lives on the GameManager object so it survives scene loads with it, and is re-armed for each level in
/// OnSceneLoaded. Gameplay reports events to it; it does not go looking for them, so nothing here runs
/// per-frame except the survive tick.
/// </summary>
public class GoalTracker : MonoBehaviour
{
    private LevelGoal[] _goals = LevelGoals.Default;
    private int[] _progress = new int[1];
    private bool _complete;
    private bool _live;
    private float _surviveCarry;

    /// <summary>Fired once, the moment the last outstanding goal is met.</summary>
    public event Action Completed;

    public LevelGoal[] Goals => _goals;
    public bool IsComplete => _complete;

    /// <summary>How many times <paramref name="index"/>'s goal has been satisfied so far.</summary>
    public int ProgressAt(int index) =>
        _progress != null && index >= 0 && index < _progress.Length ? _progress[index] : 0;

    /// <summary>Start a fresh level. Clears every count, so a retry begins from zero.</summary>
    public void Begin(LevelGoal[] goals)
    {
        _goals = goals != null && goals.Length > 0 ? goals : LevelGoals.Default;
        _progress = new int[_goals.Length];
        _complete = false;
        _surviveCarry = 0f;
        _live = true;
        Completed = null;   // the previous level's subscriber is gone with its scene
    }

    /// <summary>Stop counting - the level is over, or the player is dead.</summary>
    public void Stop()
    {
        _live = false;
    }

    /// <summary>
    /// Record one gameplay event. Name the most specific target available; <see cref="LevelGoal.Matches"/>
    /// widens it, so eating the boss also counts towards a "fish" goal without the caller knowing.
    /// </summary>
    public void Report(GoalVerb verb, GoalTarget target, int amount = 1)
    {
        if (!_live || _complete || amount <= 0) return;

        bool changed = false;
        for (int i = 0; i < _goals.Length; i++)
        {
            if (!_goals[i].Matches(verb, target)) continue;
            if (_progress[i] >= _goals[i].count) continue;
            _progress[i] = Mathf.Min(_goals[i].count, _progress[i] + amount);
            changed = true;
        }
        if (changed) CheckComplete();
    }

    /// <summary>
    /// Would this event finish the level? Asked before the boss is eaten, so the death cinematic only
    /// plays when the boss actually is the finale - on a level whose goal is something else, a full
    /// camera pan and explosion in the middle of play would be baffling.
    /// </summary>
    public bool WouldComplete(GoalVerb verb, GoalTarget target)
    {
        if (_complete) return false;
        for (int i = 0; i < _goals.Length; i++)
        {
            int progress = _progress[i];
            if (_goals[i].Matches(verb, target) && progress < _goals[i].count) progress++;
            if (progress < _goals[i].count) return false;
        }
        return true;
    }

    private void CheckComplete()
    {
        for (int i = 0; i < _goals.Length; i++)
            if (_progress[i] < _goals[i].count) return;

        _complete = true;
        _live = false;
        Action fired = Completed;
        Completed = null;      // one shot, whatever the caller does next
        fired?.Invoke();
    }

    /// <summary>
    /// Duration, counted as repeated one-second ticks so it needs no special case in Report or in the UI.
    /// Only runs while the level is actually being played: not behind the pause menu or the colour
    /// picker, and not during the opening shot, when the player has no control and cannot be at risk.
    /// </summary>
    private void Update()
    {
        if (!_live || _complete) return;
        if (PauseMenu.IsOpen || PlayerColorMenu.IsOpen || LevelStartIntro.IsRunning) return;

        PlayerFish player = PlayerFish.Current;
        if (player == null || !player.enabled) return;

        _surviveCarry += Time.deltaTime;
        if (_surviveCarry < 1f) return;

        int seconds = Mathf.FloorToInt(_surviveCarry);
        _surviveCarry -= seconds;
        Report(GoalVerb.Survive, GoalTarget.Self, seconds);
    }
}
