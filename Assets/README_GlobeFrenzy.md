# Globe Frenzy – Setup Guide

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

- **WASD** (or Arrow keys) – move on the globe.
- Eat smaller fish by touching them; avoid larger fish. Eating the largest (boss) fish wins the game.

## Tuning

- **Fish**: *Eat Radius*, *Base Scale*, *Scale Per Tier* – how big each tier looks and how close to eat.
- **GameManager**: *Boss Tier* – tier of the “final” fish (win condition).
- **FishSpawner**: *Tier Counts* – number of fish per tier; *Maintain Population* – respawn over time.
