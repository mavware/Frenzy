# Frenzy World – Setup Guide

Top-down 3D game: swim around a globe, eat smaller fish, avoid larger fish, grow, and win by eating the biggest fish.

## Scene hierarchy

1. **Globe** (empty GameObject)
   - Add **GlobeArena** component. Set *Radius* (e.g. 10).
   - Add a **Sphere** (3D Object) as child for visuals; scale to match (e.g. scale 20 for radius 10).

2. **Player** (empty GameObject at globe surface, e.g. position (0, 10, 0) if center is origin and radius 10)
   - Add **SphericalMovement** (globe center and radius auto-filled from GlobeArena).
   - Add **Fish** – set *Size Tier* = 0, tune *Base Scale* / *Scale Per Tier* / *Eat Radius*.
   - Add **PlayerFish** – set *Move Speed* (e.g. 6).

3. **GameManager** (empty GameObject)
   - Add **GameManager** – set *Max Size Tier* and *Boss Tier* (e.g. 5). *Scene To Reload* = your scene name.
   - Add **GameUI** (optional) – creates score and Game Over / Victory panels at runtime if not assigned.

4. **FishSpawner** (empty GameObject)
   - Add **FishSpawner**.
   - Create an **AI Fish prefab** (see below) and assign it to *Ai Fish Prefab*.
   - Set *Tier Counts* (e.g. 8, 6, 4, 2, 1) for how many fish per tier.
   - Assign *Globe* to the Globe object if needed.

5. **Main Camera**
   - Add **GlobeCamera**.
   - Assign *Follow Target* = Player, *Globe Center* = Globe (or leave empty to auto-detect).
   - Set *Height Above Globe* (e.g. 25) for top-down view.

## AI Fish prefab

- Create empty GameObject → add **SphericalMovement**, **Fish**, **AIFish**.
- Add a visible mesh (e.g. **Capsule** or **Cube**) as child; scale will be driven by **Fish** (tier).
- Save as prefab and assign to FishSpawner’s *Ai Fish Prefab*.

## Controls

Also listed in-game on the level-start screen and in the pause menu (`UITheme.Controls` is the one source
for all three).

- **W** (or Up) – swim forward.
- **A / D** (or Left / Right) – turn in place.
- **Space** – dash.
- **Shift** – jump (invulnerable while airborne; landing on a larger fish bounces you off).
- **Enter** – fish colour picker.
- **M** – mute / unmute.
- **Esc** – pause (Resume / Retry Level / Sound / Quit).

Eat smaller fish by touching them; avoid larger fish. Eating the boss fish clears the level.

The overworld map is where you land after every level, however it ended — cleared, or eaten. It opens
when you start a run too, showing where you are, what that level asks for, and which
boss ends the globe. **← →** move the selection and the fish swims there, one marker at a time, or
across open space if you pick a level on the other globe. Levels past the furthest you have reached are
locked and the cursor skips them. Dive In enters whichever level is selected.

**Space** or **Enter** presses the button on every between-levels screen - Dive In, Retry Level, Next
Level and the overworld's Continue - via `SubmitKey`. Enter is the colour picker during play, but those
screens claim it while they are up.

## Worlds

Each of the fifteen worlds is a **globe holding several levels** — four to six each, 79 levels before
the cycle repeats. You play a region's levels one after another, and clearing its **last** level (always a
boss fight) sends the journey off that globe and across open space to the next one, which you can see
waiting in its own colours on the overworld map. The world's name appears on the level-start banner under the
level number. They live in `Assets/Scripts/WorldTheme.cs` as plain code, no art assets involved; add
one by appending to `WorldThemes.All`, but read the three invariants in that file's header first —
each world carries its own threat-tint pair precisely so its water is free to be any colour.

The saved scene always shows world 1, because the author-time path assigns shared material assets it
must not tint. Every other world appears in play mode only.

## Level goals

Each level states an objective on the Dive In screen and tracks it in the strip under the HUD pill.
A goal is a verb, a target and a count — *Eat · bird · 3*, *Bounce off · boss · 3*, *Grow · self · 4*,
*Survive · self · 30* — and the level ends when every goal is met. "Eat the boss" is just the default
goal, which is why most levels play as they always have.

Edit them in `LevelGoals.ByLevel` in `Assets/Scripts/LevelGoal.cs`; one line per level, and a level can
list more than one goal.

A level only spawns a boss if one of its goals mentions the boss. On the others the biggest fish is one
tier smaller and there is no gold marker, no boss name on the banner and no boss line in the HUD.

## Reading the screen

- **Corner pill** – your size tier against the boss's, the tier comparison being the thing that decides
  every collision. It reads `BOSS READY` once you are big enough to eat the boss (ties go to you). Below
  it, one pip per fish still needed to gain a tier, then the level and score.
- **Tinting** – anything big enough to eat you is tinted warm red, anything you can eat cool green.
  Turn it off with *Threat Tinting* on **GameManager**.
- **Flickering** – you are in the spawn grace period and cannot be eaten.
- **Gold arrow at the screen edge** – the way to the boss while it is off screen or behind the horizon.
  It fades in as you close on the boss and stays hidden while it is more than about half a globe away, so
  it helps you finish the hunt rather than doing the whole hunt for you. Tune *Fade Out Distance* and
  *Full Strength Distance* on **BossArrow**. Once the boss is in view, the chevron hovering over it takes
  over.

## Tuning

- **Fish**: *Eat Radius*, *Base Scale*, *Scale Per Tier* – how big each tier looks and how close to eat.
- **GameManager**: *Boss Tier* – tier of the “final” fish (win condition).
- **FishSpawner**: *Tier Counts* – number of fish per tier; *Maintain Population* – respawn over time.
