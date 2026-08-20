# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

**Globe Frenzy** — a Unity 6 (`6000.3.10f1`, URP) arcade game. You swim as a fish on the *outside surface of a sphere*, eat smaller fish, avoid bigger ones, grow, and beat the level by eating the boss fish. See `Assets/README_GlobeFrenzy.md` for the manual scene-setup guide and control list.

## Working in this repo

The Unity Editor is usually open on this project while you work.

- **C# edits are safe** — Unity hot-reloads them. After editing, ask the user to check the Console, or read compile errors from `~/Library/Logs/Unity/Editor.log`.
- **Do not hand-edit `.unity`, `.prefab`, or `.asset` files.** The open Editor holds them in memory and will overwrite your changes on save. Change them instead by writing/extending an editor script under `Assets/Scripts/Editor/` and asking the user to run its `Tools > Globe Frenzy > …` menu item.
- Batch-mode compile (`/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath . -logFile -`) requires the Editor to be **closed** — it takes the `Library/` lock. Don't run it without asking.
- There are no tests for game code. The only test assembly (`kTools.Mirrors.Editor.Tests`) belongs to the third-party water asset.

### Editor tool pipeline (`Tools > Globe Frenzy`)

Asset generation is ordered — later steps consume the output of earlier ones:

1. **Create AI Fish Visual Prefabs** — strips colliders from `Assets/Models/*.FBX` → `Assets/Resources/AIFishVisuals/*.prefab`
2. **Create AI Fish Animator Controllers** → `Assets/Resources/FishAnimators/*.controller`
3. **Setup AI Fish Tier Config** — builds `Assets/Resources/FishTierConfig.asset`, wiring the above into tiers/bosses
4. **Setup Scene** — builds the full playable hierarchy (Globe, Player, GameManager, FishSpawner, camera)

Adding a new fish species means adding its FBX name to the arrays in **both** `CreateAIFishVisualPrefabs.cs` and `GlobeFrenzySetup.SetupAIFishTierConfig()`, then re-running steps 1–3.

### Scenes

`Assets/Some scene.unity` is the real playable scene. `Assets/Scenes/SampleScene.unity` is the empty template but is the only scene in Build Settings — a build currently ships the empty scene, and it only "works" because `GameManager.CreateRuntimeSetup()` rebuilds everything at runtime.

## Architecture

### Everything is spherical — `SphericalMovement` owns position

`SphericalMovement` is the source of truth for where an object is: a normalized direction from the globe center (`_positionOnSphere`) plus a tangent heading (`_forwardTangent`). `transform.position` is *derived* each frame from `direction * (radius + heightOffset + jumpOffset)`.

Never write `transform.position` or `transform.rotation` for gameplay objects. Go through `MoveInTangentDirection()`, `Turn()`, `SetPositionOnSphere()`, `FaceToward()`, `SetJumpOffset()`, `SetHeightOffset()` (birds use the last one to fly above the water). `RecoverPosition()` re-syncs from the transform if something desyncs it.

`GlobeArena` owns radius and center and is auto-found via `FindFirstObjectByType` — most components self-wire this way rather than requiring inspector references.

### Size tiers drive everything

`Fish.sizeTier` (int) is the single stat: it sets world scale (`baseScale + tier * scalePerTier`, times an optional `scaleMultiplier` — bosses get 1.5×), `EatRadius`, and `ContactRadius` (`EatRadius * contactRadiusFraction`), and it decides who eats whom. **The player wins ties** (`fish.SizeTier < other.SizeTier` → skip), so every collision resolves.

### No physics, no colliders

Eating and death are distance checks in `PlayerFish.Update()` (`TryEat`, `CheckDeathFromLargerFish`), which call `FindObjectsByType<Fish>()` **every frame**. This is the hot path — if fish counts grow, that's the thing to fix (cache the list, or have `FishSpawner` maintain a registry). Colliders are deliberately stripped from visual prefabs.

Player growth is gated on a counter, not on tier parity: eating `fishRequiredToGrow` (default 3) creatures of any tier grants +1 tier.

### `GameManager` is a persistent singleton that re-bootstraps scenes

`GameManager` is `DontDestroyOnLoad` with a **`static int _currentLevel`** that survives scene loads. Level progression is just "reload the same scene with level+1":

- `OnSceneLoaded` → if no `GlobeArena` exists, `CreateRuntimeSetup()` builds the entire hierarchy in code; otherwise it *patches* the authored scene (`EnsureGlobeOceanSetup`, `EnsurePlayerVisual`, `EnsurePlayerOnEquator`, `EnsureBirdSpawner`) and re-applies the skybox.
- Consequence: the scene exists in two parallel forms — authored in `Some scene.unity` and constructed in `GameManager`/`GlobeFrenzySetup`. **Gameplay-object changes usually need to be made in all the places that build them**, or they'll silently apply only to a fresh runtime build or only to the saved scene.
- `BossTier = min(bossTierBase + level, maxSizeTier)`; eating a fish at `BossTier` triggers `Victory()`, which increments the static level.

`FishSpawner.Start()` reads `GameManager.Instance.CurrentLevel`/`BossTier` and derives per-tier counts from a formula (`12 + level*3 - tier*2`, one boss at top tier) — `tierCounts` in the inspector is overwritten at runtime.

### Visuals are data-driven through `FishTierConfig`

`FishTierConfig` (ScriptableObject at `Assets/Resources/FishTierConfig.asset`) maps tier → array of visual prefabs + mesh scale + rotation + animator, and level → boss visual. `FishSpawner.ApplyVisual()` swaps the spawned prefab's placeholder child for a random variant from the tier entry.

The child GameObject **must be named `Visual`** — `Fish.OrientCapsuleVisual()` and `PlayerFish.UpdateJumpTilt()` both use `transform.Find("Visual")`. Models face the wrong way by default, hence `visualRotationEuler` defaulting to `(-90, 0, 0)` everywhere; `AIFishVisualSettings` / `PlayerVisualSettings` carry per-prefab overrides.

Animation is driven by a single `Speed` float on the Animator plus `animator.speed` for dash/jump (`Fish.SetMovementSpeed` / `SetAnimationSpeed`). Speed is kept above 0.1 even when idle to stay in the Swim state.

### AI

`AIFish` tiers 0–2 only wander in straight lines; tier 3+ flee larger fish and chase smaller ones within `detectionRadius`. `AIBird`/`Bird`/`BirdSpawner` mirror the fish stack but fly at a `heightOffset` above the surface and are eaten by strictly-larger fish only.

### Input

`PlayerFish.ReadInput()` reads legacy `Input.GetAxisRaw` **and** falls back to the new Input System (`Keyboard.current`) under `#if ENABLE_INPUT_SYSTEM`. Keep both paths when touching input. W = forward, A/D = turn in place, Space = dash, Shift = jump (invulnerable while airborne; landing on a larger fish bounces instead of killing).

### Rendering

Custom shaders live in `Assets/Shaders/`: `Universal Render Pipeline/Ocean Water` (globe surface) and `Skybox/Stylized Cosmic`, both applied in code by `Shader.Find` at runtime — renaming a shader breaks the lookup silently. `Assets/AureDevGames/` is a third-party stylized water package; treat it as vendored and don't refactor it.
