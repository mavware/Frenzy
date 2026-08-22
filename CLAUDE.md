# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

**Frenzy World** — a Unity 6 (`6000.3.10f1`, URP) arcade game. You swim as a fish on the *outside surface of a sphere*, eat smaller fish, avoid bigger ones, grow, and beat the level by eating the boss fish. See `Assets/README_FrenzyWorld.md` for the manual scene-setup guide and control list.

## Working in this repo

The Unity Editor is usually open on this project while you work.

- **C# edits are safe** — Unity hot-reloads them. After editing, ask the user to check the Console, or read compile errors from `~/Library/Logs/Unity/Editor.log`.
- **Do not hand-edit `.unity`, `.prefab`, or `.asset` files.** The open Editor holds them in memory and will overwrite your changes on save. Change them instead by writing/extending an editor script under `Assets/Scripts/Editor/` and asking the user to run its `Tools > Frenzy World > …` menu item.
- Batch-mode compile (`/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath . -logFile -`) requires the Editor to be **closed** — it takes the `Library/` lock. Don't run it without asking.
- There are no tests for game code. The only test assembly (`kTools.Mirrors.Editor.Tests`) belongs to the third-party water asset.

### Editor tool pipeline (`Tools > Frenzy World`)

Asset generation is ordered — later steps consume the output of earlier ones:

1. **Create AI Fish Visual Prefabs** — strips colliders from `Assets/Models/*.FBX` → `Assets/Resources/AIFishVisuals/*.prefab`
2. **Create AI Fish Animator Controllers** → `Assets/Resources/FishAnimators/*.controller`
3. **Setup AI Fish Tier Config** — builds `Assets/Resources/FishTierConfig.asset`, wiring the above into tiers/bosses
4. **Setup Scene** — runs `GlobeSceneBuilder` against the AssetDatabase, baking the full playable hierarchy into the open scene (Globe + water/floor, Player + fish visual, GameManager, FishSpawner, BirdSpawner, camera). Idempotent: re-run it after changing the builder to bring the saved scene back in step.
5. **Fix Build Settings Scenes** — one-off; keeps `FrenzyWorld.unity` as scene 0. Already run.

Adding a new fish species means adding its FBX name to the arrays in **both** `CreateAIFishVisualPrefabs.cs` and `FrenzyWorldSetup.SetupAIFishTierConfig()`, then re-running steps 1–3.

### Scenes

`Assets/Scenes/FrenzyWorld.unity` is the real playable scene and is scene 0 in Build Settings. `Assets/Scenes/SampleScene.unity` is the empty template, still listed but disabled. Level progression is `SceneManager.LoadScene(GetActiveScene().name)`, so the scene can be renamed freely — nothing loads it by a hardcoded name.

## Architecture

### Everything is spherical — `SphericalMovement` owns position

`SphericalMovement` is the source of truth for where an object is: a normalized direction from the globe center (`_positionOnSphere`) plus a tangent heading (`_forwardTangent`). `transform.position` is *derived* each frame from `direction * (radius + heightOffset + jumpOffset)`.

Never write `transform.position` or `transform.rotation` for gameplay objects. Go through `MoveInTangentDirection()`, `Turn()`, `SetPositionOnSphere()`, `SetRandomHeading()`, `FaceToward()`, `SetJumpOffset()`, `SetHeightOffset()` (birds use the last one to fly above the water). `RecoverPosition()` re-syncs from the transform if something desyncs it.

`MoveInTangentDirection` is a **great-circle rotation** of the (position, heading) pair by `distance / radius` radians — exact, and defined everywhere on the sphere. Do not reintroduce theta/phi integration: it needs a pole clamp, and that clamp made the poles a trap you could not swim over (a fish heading north pinned itself to a ring 1.15° out and orbited it). The returned heading is the correct parallel transport, so "straight" really is a great circle.

**Anything spawned must be given a heading**, with `SetRandomHeading()`. A prefab instantiated at `Quaternion.identity` starts with `forward` = world +Z, and `SphericalMovement.Awake` projects that onto the tangent plane — so a whole population shares one heading field whose flow lines are the meridians of that axis, and every creature swims into the two points those meridians meet. That, not the poles, is what made fish congregate.

`GlobeArena` owns radius and center and is auto-found via `FindFirstObjectByType` — most components self-wire this way rather than requiring inspector references.

### Size tiers drive everything

`Fish.sizeTier` (int) is the single stat: it sets world scale (`baseScale + tier * scalePerTier`, times an optional `scaleMultiplier` — bosses get 1.5×), `EatRadius`, and `ContactRadius` (`EatRadius * contactRadiusFraction`), and it decides who eats whom. **The player wins ties** (`fish.SizeTier < other.SizeTier` → skip), so every collision resolves.

### No physics, no colliders

Eating and death are distance checks in `PlayerFish.Update()` (`TryEat`, `CheckDeathFromLargerFish`); AI steering is the same kind of check in `AIFish.ScanNeighbours()`. All of them walk **`ActorRegistry`** — static lists that `Fish` and `Bird` add themselves to in `Awake` and remove themselves from in `OnDestroy` — rather than calling `FindObjectsByType` per check, which was the frame hitch. Membership is by lifetime, not enabled state, and entries can be null mid-frame (`Destroy` is deferred), so **null-check as you iterate**. Colliders are deliberately stripped from visual prefabs.

Player growth is gated on a counter, not on tier parity: eating `fishRequiredToGrow` (default 3) creatures of any tier grants +1 tier.

### `GameManager` is a persistent singleton that re-bootstraps scenes

`GameManager` is `DontDestroyOnLoad` with a **`static int _currentLevel`** that survives scene loads. Level progression is just "reload the same scene with level+1":

- `OnSceneLoaded` → `GlobeSceneBuilder.Build()` (find-or-create for every object, so it both builds a scene that loads empty and completes the authored one), then re-applies the skybox.
- **`GlobeSceneBuilder` is the single definition of what a level contains.** `GameManager` runs it at runtime and `Tools > Frenzy World > Setup Scene` runs it when authoring; the only thing that differs is where assets come from, behind `IGlobeSceneAssets` (`RuntimeGlobeSceneAssets` = `Resources` + `Instantiate` + per-instance materials; `EditorGlobeSceneAssets` = `AssetDatabase` + prefab links + shared material/mesh assets). **Add gameplay objects there, not in `GameManager` or `FrenzyWorldSetup`.**
- The saved `FrenzyWorld.unity` is still a third copy of the same hierarchy, but it is now produced by the builder — re-run Setup Scene rather than hand-authoring objects it owns.
- `BossTier = min(bossTierBase + level, maxSizeTier)`; eating a fish at `BossTier` triggers `Victory()`, which increments the static level.

`FishSpawner.Start()` reads `GameManager.Instance.CurrentLevel`/`BossTier` and derives per-tier counts from a formula (`12 + level*3 - tier*2`, one boss at top tier) — `tierCounts` in the inspector is overwritten at runtime.

### Visuals are data-driven through `FishTierConfig`

`FishTierConfig` (ScriptableObject at `Assets/Resources/FishTierConfig.asset`) maps tier → array of visual prefabs + mesh scale + rotation + animator, and level → boss visual. `FishSpawner.ApplyVisual()` swaps the spawned prefab's placeholder child for a random variant from the tier entry.

The child GameObject **must be named `Visual`** — `Fish.OrientCapsuleVisual()` and `PlayerFish.UpdateJumpTilt()` both use `transform.Find("Visual")`. Models face the wrong way by default, hence `visualRotationEuler` defaulting to `(-90, 0, 0)` everywhere; `AIFishVisualSettings` / `PlayerVisualSettings` carry per-prefab overrides.

Animation is driven by a single `Speed` float on the Animator plus `animator.speed` for dash/jump (`Fish.SetMovementSpeed` / `SetAnimationSpeed`). Speed is kept above 0.1 even when idle to stay in the Swim state.

### AI

`AIFish` tiers 0–2 only wander in straight lines; tier 3+ flee larger fish and chase smaller ones within `detectionRadius`. `AIBird`/`Bird`/`BirdSpawner` mirror the fish stack but fly at a `heightOffset` above the surface and are eaten by strictly-larger fish only.

### Input

`PlayerFish.ReadInput()` reads legacy `Input.GetAxisRaw` **and** falls back to the new Input System (`Keyboard.current`) under `#if ENABLE_INPUT_SYSTEM`. Keep both paths when touching input. W = forward, A/D = turn in place, Space = dash, Shift = jump (invulnerable while airborne; landing on a larger fish bounces instead of killing), Enter = colour picker, Esc = pause, M = mute.

The control list itself lives once, in `UITheme.Controls`, and is drawn by both the level-start screen and the pause menu — add a key there and both pick it up.

**`SubmitKey`** makes Space/Enter press a button. Attach it to the `Button` and it listens only while that button is on screen (panels are shown with `SetActive`, so an inactive panel's handler is inactive too), with a short arm delay so dying mid-dash doesn't skip the screen that just appeared. It is one-shot, defers to `PauseMenu` / `PlayerColorMenu` / `LevelStartIntro`, and owns the only copy of the two-input-path key read.

### UI

`UITheme` holds the palette, the procedurally generated sprites (nothing is imported, because the scene exists in two parallel forms and inspector-wired assets only work in one) and the factories the panels are built from.

Two singletons keep a canvas alive across scene loads — `PauseMenu` (Esc) and `PlayerColorMenu` (Enter) — both self-bootstrapping from `RuntimeInitializeOnLoadMethod` so neither form of the scene has to wire them. Their canvases carry a **`PersistentOverlayCanvas`** marker, and level UI finds its canvas through **`UITheme.FindSceneCanvas()`**, which skips them: parenting level UI to a surviving canvas would stack a second copy of it on every level change. Both freeze the game with `Time.timeScale = 0` and restore the previous value, and both make `PlayerFish.Update` early-return, since it would otherwise keep resolving eats and deaths behind the menu.

The HUD (`GameUI`) leads on **your tier against `GameManager.BossTier`** — that comparison decides every collision — with growth pips under it (`PlayerFish.GrowthProgress` / `FishRequiredToGrow`). `BossArrow` pins a screen-edge arrow to the boss whenever it is off screen or behind the globe's horizon, fading in by arc distance so it is only there for the last stretch; `BossMarker` covers the case where you can already see it. `ThreatTint` multiplies a red or green tint onto each AI creature's material instances by tier against the player, refreshed only when the player's tier changes; `GameManager.threatTinting` turns it off.

### Rendering

Custom shaders live in `Assets/Shaders/`: `Universal Render Pipeline/Ocean Water` (globe surface) and `Skybox/Stylized Cosmic`, both applied in code by `Shader.Find` at runtime — renaming a shader breaks the lookup silently. `Assets/AureDevGames/` is a third-party stylized water package; treat it as vendored and don't refactor it.
