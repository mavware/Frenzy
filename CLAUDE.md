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

1. **Fix Fish Animation Looping** — turns on `loopTime` for every model's clips. The importer setting is the one that persists; `AnimationClip.wrapMode` is discarded on reimport.
2. **Create AI Fish Visual Prefabs** — strips colliders from `Assets/Models/*.FBX` → `Assets/Resources/AIFishVisuals/*.prefab`
3. **Create AI Fish Animator Controllers** → one per species in `Assets/Resources/FishAnimators/*.controller`
4. **Create Per-Variant Fish Animators** — builds a controller from each *visual prefab's own rig* and attaches it to that prefab. **Do not skip this.** Clips bind to bones by transform path and the pack's variants do not share skeletons, so a species-level controller only drives the one variant it was built from and leaves the rest frozen. This step is the only reason a tier can mix species at all — `FishSpawner.ApplyVisual` prefers the prefab's own animator and falls back to the tier's controller.
5. **Normalize Fish Mesh Scale** — sets each prefab's `meshScale` so every fish is 5 units long at scale 1. **Required after step 2.** The models vary ~7× in native size (Guppy 0.095, StingRay 0.675), so without it world size tracks whichever species the spawner picked rather than the tier — the StingRay boss came out 126 units long on a globe 377 around.
6. **Setup AI Fish Tier Config** — builds `Assets/Resources/FishTierConfig.asset`, wiring the above into tiers/bosses
7. **Setup Scene** — runs `GlobeSceneBuilder` against the AssetDatabase, baking the full playable hierarchy into the open scene (Globe + water/floor, Player + fish visual, GameManager, FishSpawner, BirdSpawner, camera). Idempotent: re-run it after changing the builder to bring the saved scene back in step.
8. **Fix Build Settings Scenes** — one-off; keeps `FrenzyWorld.unity` as scene 0. Already run.

Adding a fish means adding its FBX name to **three** arrays, not two: `CreateAIFishVisualPrefabs.FbxPaths`, `FrenzyWorldSetup.SetupAIFishTierConfig()`'s `tierFbxNames` (or `bossNames`), and — if it is a *new species* — one representative variant in `CreateAIFishAnimators.SpeciesFbxPaths`. Then re-run steps 1–6.

All 100 fish models in `Assets/Models` are wired in: 94 across the six tiers, 12 as bosses for levels 1–12 (a boss species is also an ordinary tier fish, so you meet a normal-sized one before the level's outsized, gold-marked king of the same species). Tiers mix species by rough real-world size rather than being one species each. Note that **tier 5 almost never spawns as an ordinary fish** — `BossTier` saturates at 5 from level 2, and `FishSpawner` gives the boss tier a count of exactly 1 — so tier 5 is only reached as the boss.

`GetBossEntry` **wraps past the last authored level**, exactly as `WorldThemes.ForLevel` does and with the same negative-safe modulo, so the two stay in step forever: level 13 is Cosmic Lagoon *and* Arowana, level 25 likewise. A level *inside* the authored range with no entry is treated as a genuine gap and still returns null — only levels past the end cycle. Entries carry their own `level` field rather than being positional, so the lookup cannot simply index the array.

`Create AI Fish Visual Prefabs` overwrites existing prefabs, but **preserves** their `AIFishVisualSettings` mesh scale and rotation when it does — otherwise every rebuild silently resets the normalization from step 5 and the long models become enormous again.

A naming trap: `ButterflyFish_01–04` and `ButterFlyFish_05–08` differ only in the capital F, which makes `GetSpeciesName` return two different species whose controller paths collide on a case-insensitive filesystem. Unity resolves it with a meta-file rename warning; the per-variant animators mean it does not matter in practice.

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

### Level goals decide when a level ends

`LevelGoal` / `LevelGoals` (`Assets/Scripts/LevelGoal.cs`) and `GoalTracker` replace the hard-wired "eat the boss wins". A goal is **verb + target + count** — `Eat · bird · 3`, `BounceOn · boss · 3`, `Grow · self · 4` — and a level ends when *all* of its goals are met. **"Eat the boss once" is simply the default goal**, so a level with nothing authored plays exactly as it always did.

Duration needs no special case: `Survive · self · 30` is thirty one-second ticks, counted by the same `Report` path as everything else, so it displays and completes like any other goal.

- **Reports name the most specific target**; `LevelGoal.Matches` widens. `Any` matches everything, and a **boss also satisfies a fish goal** because it is one. Callers never have to know that.
- `GameManager` owns the tracker and re-arms it per level in `OnSceneLoaded`. `Begin` clears progress *and* the previous level's `Completed` subscriber — the old scene's subscriber would otherwise fire on the new level.
- **The boss cinematic only plays when the boss is actually the finale.** `WouldComplete(Eat, Boss)` is asked *before* the bite; on a level whose goal is something else the boss dies as an ordinary meal, because a full camera pan and explosion mid-level reads as the level ending when it has not.
- There are more regions (15) than boss entries (12), so the last three reuse the first three via `GetBossEntry`'s wrap: Solar Flare gets the Arowana, Aurora the Sting Ray, Bone Reef the Flowerhorn. Adding entries 13–15 to `FrenzyWorldSetup` would give them their own.
- **Bosses belong to globes, not levels** — `FishTierConfig.BossSlotForLevel` maps a level to its world index + 1, so entry 1 is the first region's boss. Keying them by absolute level (which is what they were before globes held several levels) handed each region whichever entry its final level number happened to land on.
- **The last level of every globe is the boss**, and only that level: `LevelGoals.ForLevel` returns the boss hunt when `WorldThemes.IsLastLevelOfWorld`, so each region has a climax and the journey onward is earned. Verified across levels 1–200 that "last level of a globe" and "requires a boss" agree exactly.
- Levels before it take an objective from `Rotation`, offset by globe index so two regions do not open with the same task. A globe can speak for itself through `Overrides`, keyed by world index — world 0 is hand-written so the opening levels introduce the verbs in order.
- **A level only gets a boss if a goal names one** (`LevelGoals.RequiresBoss`). Otherwise `FishSpawner` stops one tier short — the water is still full of things that can eat you, there is just nothing pretending to be the objective — and `GameManager.IsBoss` returns false for everything, so a large ordinary fish cannot trigger the cinematic or the win. The HUD's boss readout, the level banner's boss name and `BossMarker`/`BossArrow` all go quiet with it, rather than advertising a fish that is not in the water.
- Goals wrap past the last authored level, in step with `WorldThemes.ForLevel` and `GetBossEntry`.
- Adding a verb means a case in `Describe`/`ShortLabel` and a `Report` call at the point the event happens — the tracker itself needs no change.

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

`AIFish` tiers 0–2 only wander in straight lines; tier 3+ flee larger fish and chase smaller ones within `detectionRadius`. `AIBird`/`Bird`/`BirdSpawner` mirror the fish stack but fly at a `heightOffset` above the surface. **Birds sit on half-steps**: `Bird.TierOffset` (0.5) puts a tier-N bird above every tier-N fish and below every tier-N+1 one, in world scale and in the hierarchy alike, so no fish/bird pairing is ever a tie. Compare a bird to a fish through `Bird.SizeRank`, never `SizeTier` — a tie used to leave the bird inert, untinted, and indistinguishable from a meal. `ThreatTint.Attach` takes that same rank as a float, which is the whole of the eating rule: `rank > playerTier` is danger, anything else is prey (fish pass their tier outright, so the player still wins ties against fish).

### Input

`PlayerFish.ReadInput()` reads legacy `Input.GetAxisRaw` **and** falls back to the new Input System (`Keyboard.current`) under `#if ENABLE_INPUT_SYSTEM`. Keep both paths when touching input. W = forward, A/D = turn in place, Space = dash, Shift = jump (invulnerable while airborne; landing on a larger fish bounces instead of killing), Enter = colour picker, Esc = pause, M = mute.

The control list itself lives once, in `UITheme.Controls`, and is drawn by both the level-start screen and the pause menu — add a key there and both pick it up.

**`SubmitKey`** makes Space/Enter press a button. Attach it to the `Button` and it listens only while that button is on screen (panels are shown with `SetActive`, so an inactive panel's handler is inactive too), with a short arm delay so dying mid-dash doesn't skip the screen that just appeared. It is one-shot, defers to `PauseMenu` / `PlayerColorMenu` / `LevelStartIntro`, and owns the only copy of the two-input-path key read.

### UI

`UITheme` holds the palette, the procedurally generated sprites (nothing is imported, because the scene exists in two parallel forms and inspector-wired assets only work in one) and the factories the panels are built from.

Two singletons keep a canvas alive across scene loads — `PauseMenu` (Esc) and `PlayerColorMenu` (Enter) — both self-bootstrapping from `RuntimeInitializeOnLoadMethod` so neither form of the scene has to wire them. Their canvases carry a **`PersistentOverlayCanvas`** marker, and level UI finds its canvas through **`UITheme.FindSceneCanvas()`**, which skips them: parenting level UI to a surviving canvas would stack a second copy of it on every level change. Both freeze the game with `Time.timeScale = 0` and restore the previous value, and both make `PlayerFish.Update` early-return, since it would otherwise keep resolving eats and deaths behind the menu.

**There is one overworld, reached three ways, and it behaves identically in all of them** — clearing a level, starting a run, and dying. `Play` and `Browse` both funnel into a single `Sequence`, whose only branch is `journey`: whether there is a swim to watch before browsing begins. Death used to end on a card whose only exit was "retry this level", which made it the one outcome you could not choose your way out of, and left two screens doing the same job.

**The map opens a session, not just a victory.** `GameManager` shows `OverworldView.Browse` on the first scene load of a run (`_shownOpeningMap`), so starting at level 4 lands on the map with the level named, its objective shown, and the arrows live — rather than dropping straight onto a Dive In screen with nowhere to go. It is deliberately once per session: after that a scene load means a retry, or a level the map itself just chose (`LevelTransition.FromOverworld`), and returning to the map would be in the way. `Restart` clears the flag so a fresh run gets it again.

`OverworldView` lays out **one globe's chain at a time** — `DirectionForLevel` positions a marker by its place on its own globe, so level 5 (first of the second region) sits exactly where level 1 does. When a journey crosses a region boundary it builds a **second globe** beside the first (`BuildFarGlobe`: the same mesh, a copy of the water material dressed in the destination's colours) and the fish arcs through open space to it, with the camera pulling wide to hold both. `SphericalMovement` is disabled for that crossing — it pins the fish to the live globe's surface and cannot represent being between two.

While browsing, the **fish follows the selection** (`SwimTowardSelection`) — same-globe hops rotate its radial direction toward the target with `Vector3.RotateTowards`, which sweeps it along the great circle the dotted path is drawn on; a selection on the other globe is a straight crossing until it arrives and adopts that centre. It steers from where the fish *actually is*, so changing your mind mid-swim turns it around instead of snapping. **`SphericalMovement` is switched off for the whole browsing phase** — it pins the fish to the live globe and cannot represent being on the far one or between the two.

`OverworldView` is also a **level picker**, not just a cutscene. The camera frames one level at a time (`CameraPoseForLevel`), rides the travel arc so it ends centred on the destination, then arrows walk the selection along the chain and Dive In enters whatever is selected — `Play`'s callback is `Action<int>`, carrying the chosen level rather than meaning "go on".

That needs **`GameManager._highestLevel` kept separate from `_currentLevel`**: replaying level 3 must not drag the frontier back to 4 and re-lock everything past it. `GoToLevel` clamps to `_highestLevel` so the picker can never skip ahead, and leaves the frontier untouched. Markers above it draw in `lockedColor` and the cursor cannot reach them, so there is no way to select something Dive In would refuse.

Marker longitude is capped by `totalLongitudeSpan` (300°) rather than being `index * longitudePerLevel` outright — with 12+ levels the old spacing lapped the globe and stacked level 8 on top of level 1.

`LevelStartIntro` has **two ways in, and both must show the level's identity**. A fresh start builds the full screen — banner, controls legend, Dive In button — and waits. Arriving from the overworld (`LevelTransition.FromOverworld`) skips the button, because the player already chose to dive in, but still puts up the same banner as a non-interactive title card that fades out across the fly-down. Skipping the banner too made the *only* normal route into a level the one that never named it.

The HUD (`GameUI`) leads on **your tier against `GameManager.BossTier`** — that comparison decides every collision — with growth pips under it (`PlayerFish.GrowthProgress` / `FishRequiredToGrow`). `BossArrow` pins a screen-edge arrow to the boss whenever it is off screen or behind the globe's horizon, fading in by arc distance so it is only there for the last stretch; `BossMarker` covers the case where you can already see it. `ThreatTint` multiplies a red or green tint onto each AI creature's material instances by tier against the player, refreshed only when the player's tier changes; `GameManager.threatTinting` turns it off.

### Worlds (per-level environments)

`WorldTheme` / `WorldThemes` (`Assets/Scripts/WorldTheme.cs`) hold **fifteen worlds, each a globe holding several levels** — not one world per level. Each declares its own `levelCount` (4–6 today, 79 levels per full cycle), so a globe can be a short introduction or a long finale.

Because the counts differ there is no division that maps level to globe: `WorldIndexForLevel` **walks** the table accumulating counts. `LevelWithinWorld` gives the 1-based position on that globe, `IsLastLevelOfWorld` says whether clearing it means leaving, and `TotalLevelsPerCycle` is the wrap point. All of them are negative-safe and wrap, so level 64 is Cosmic Lagoon level 1 again. A world owns the water colours, the seven skybox properties, the seafloor, the directional light, and **its own `dangerTint`/`preyTint` for `ThreatTint`** — that last one is what lets the water be any colour without the size hierarchy going unreadable.

A static table in code, not a ScriptableObject, for the same reason `UITheme` and `GlobeSkybox` are static: the scene exists in two parallel forms and an inspector-wired asset works in only one.

**Two facts about what is actually on screen, learned the hard way — author against these, not against the property names:**

- **The sky gradient is invisible in play.** The shader clamps with `saturate(dir.y)`, so the entire lower hemisphere is a flat `skyHorizon` fill — and the gameplay camera looks *down* at the globe. `skyTop` and `skyMid` are effectively never seen. `skyHorizon` alone is the backdrop.
- **`surfaceFoam` is the globe's colour, not `waterShallow`.** The foam network covers the whole sphere and the body only shows in the cells between veins. Two consequences, both learned by rendering the wrong thing repeatedly:
  - **To get a coloured globe, colour the foam.** A white or cream `surfaceFoam` renders a *grey* globe no matter how saturated the water beneath it is — Verdigris came out cream over green water, and Miami Sunset and Bubblegum both came out pale grey over teal and mint until their foam was tinted aqua and mint. Dimming the foam is not enough; it has to carry the hue.
  - **Contrast is `skyHorizon` against `surfaceFoam`.** Setting the sky to complement the water *body* puts the same hue on both and the globe vanishes into its backdrop — this is what happened to Copper Reef and Sulphur Springs before they were inverted.

Three invariants are documented on `WorldThemes` and must hold for any new world: danger/prey tints have to separate against *that world's* water; water luminance stays roughly 0.10–0.45 (or the translucent UI plates and the overworld path dots stop reading); and `lightIntensity * ambientIntensity` stays above ~0.7 (or the tints collapse toward brown).

**Threading**: `GlobeSceneBuilder.Options.theme` is the single seam both build paths already pass through. `IGlobeSceneAssets` carries the theme on `ApplyWaterMaterial` / `ApplyFloorMaterial` / `ApplySkybox`.

**What must never be tinted.** The runtime path tints only throwaway copies — `Object.Instantiate(_waterMaterial)` and `renderer.material` — so `Assets/Materials/GlobeWater.mat` is never written. The **editor path deliberately ignores the theme for water**, because it assigns the shared asset; the saved scene therefore always shows world 1, which is why world 1's values are copied verbatim from the existing assets. Retuning `GlobeWater.mat` or `StylizedSkybox.mat` in the inspector silently desyncs world 1.

`GameManager.ApplyStylizedSkybox` is gone: the skybox is part of the build now (`GlobeSceneBuilder.BuildEnvironment`). Its old guard meant `GlobeSkybox.Configure` had literally never run, because the authored scene ships with the stylized skybox already assigned — so the live look came from `StylizedSkybox.mat`, which had drifted from the code (`_StarBrightness` 2 vs 1.4, `_StarSize` 1.5 vs 4). The runtime skybox material is created once, kept in a static with `HideFlags.DontUnloadUnusedAsset`, and re-tinted per level; `RenderSettings` is per-scene, so re-applying every load is mandatory, and `DynamicGI.UpdateEnvironment()` is what makes ambient follow the sky.

### Effects

`WaterEffects` is a single pooled system (192 spheres, one `Update` loop for all of them) serving two
kinds of mote — a component per mote would make the most numerous thing in the game something nobody is
meant to notice. Both are tinted from `WorldThemes.Current.surfaceFoam` via a `MaterialPropertyBlock`, so
churn reads as *this* water without a material each.

- **Wake** (`WakeTrail`, on the player) — flat patches lying *on* the surface, scaled thin on the radial
  axis so a sphere becomes a patch of water rather than a ball floating in it. Emitted as a **pair**, one
  either side of the tail and drifting apart, so the trail opens into a V instead of reading as a line of
  dots. Measured in `LateUpdate` after movement has run, and gated on real travel so a drifting fish
  leaves nothing. **Disabled by `OverworldView.SuspendGameplay`** — the map is not gameplay, and during a
  region crossing the fish is in open space with no surface to disturb.
- **Bubble** — what a burst leaves. These lift away from the surface and shrink, because a burst wants to
  leave the water and a wake does not. `Fish.OnEatenBy` / `Bird.OnEatenBy` fire them scaled by body
  radius; the boss needs its own call in `BossDeathSequence.Explode` because it never goes through
  `OnEatenBy` — that sequence owns removing it.
- The material is **alpha-blended**, set up by hand in `MakeTransparent` (URP needs `_Surface`, `_Blend`,
  the blend factors, `_ZWrite`, the `_SURFACE_TYPE_TRANSPARENT` keyword *and* the render queue; it infers
  none of them from the others). Worth it: foam has to fade, and a wake that vanishes by shrinking reads
  as closing up rather than dispersing.
- The shader is resolved by name at runtime, so `Universal Render Pipeline/Unlit` must stay in Always
  Included Shaders. It is; see the Worlds section for why that matters.

**Rim scatter is written but DISABLED** — the glow-shell block in `GlobeSceneBuilder.BuildGlobe` is
commented out, which is the whole switch. Everything else is left intact and unused:
`Assets/Shaders/GlobeAtmosphere.shader`, `IGlobeSceneAssets.ApplyAtmosphereMaterial` and both its
implementations, `WorldThemes.ApplyToAtmosphere`, `WorldTheme.rimIntensity`, and
`GlobeArena.atmosphereScale`. To bring it back, uncomment that block and the entry in
`RuntimeShaderCheck`, and delete the stale-shell cleanup line that sits above it. The shader is still in
Always Included Shaders; remove it there too if the decision is permanent.

### Rendering

Custom shaders live in `Assets/Shaders/`: `Universal Render Pipeline/Ocean Water` (globe surface) and `Skybox/Stylized Cosmic`, both applied in code by `Shader.Find` at runtime — renaming a shader breaks the lookup silently. `Assets/AureDevGames/` is a third-party stylized water package; treat it as vendored and don't refactor it.
