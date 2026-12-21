---
title: World view (street, van, camera, look)
type: system
summary: "The world side of the game: the endless street, the delivery van with its cargo box, the DeliveryDirector that plays each phase, the camera rig and shots, and the sky, light and post-processing."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/Director
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/Van
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/Street
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/Camera
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/Look
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/World
updated: 2026-12-21
status: current
tags: [world, camera, van, street, look]
---

# World view (street, van, camera, look)

## Purpose

Show the city and the van, and play the world side of each phase of a house: drive in, open the roof, frame the packing view, close the roof, drive off, show a calm overview. The game rules stay in `GameSession`; the world only calls `BeginPacking()` and `CompleteDeparture()` ([Architecture](architecture.md)).

## How it works

Everything ships in one prefab, `Prefabs/World/World.prefab`:

```
World
  Street            StreetGenerator: builds the endless street at runtime
  Van               DeliveryVan (nested prefab Van.prefab), faces +X
  Sun               directional light, soft shadows
  Atmosphere        WorldAtmosphere: sky material, ambient gradient, fog
  Post Processing   global Volume, profile Art/Rendering/WorldVolumeProfile
  Camera Rig        CameraRig + Main Camera (tag MainCamera, post-processing on)
  Delivery Director DeliveryDirector: reacts to GameSession phases
```

A scene needs `World.prefab`, a `GameContext` and a `PackingStage`. The director finds the last two by type if its fields are empty. `Scenes/Sandbox_World.unity` is the example.

### Phase flow

| Phase | What the director does |
| --- | --- |
| Start (`Awake`) | Sizes the cargo box to `Cargo.Size`, builds the street around stop 0, parks the van before it, calls `PackingStage.SetCargoBay`, points the pile area at stop 0. |
| `PileReset` | Moves to the next stop and calls `SetPileArea` for it, so the pile is placed at the new house before the van drives there. |
| `Arriving` | Recycles street segments, chase camera, drives to the stop (ease in-out), waits 0.3 s, opens the lid and folds the tailgate down while the camera blends to the packing shot, stops all body sway, snaps the box to `Cargo.Size`, then `BeginPacking()`. |
| `Departing` | Closes the lid (bounce), chase camera, drives to the waiting spot half a block on, then `CompleteDeparture()`. |
| `Summary` | Slow-swaying overview shot of the van and the street (the UI shows the receipt on top). |
| `CargoUpgraded` | The box grows to the new size with an overshoot; the van body pops. The box owns this tween, so leaving for the next house at once does not cut it short. |

The director subscribes in `Awake` (it runs at order -500, after `GameContext` at -1000), because `GameContext.Start` starts the first house before other `Start` methods run.

### Street

`StreetGenerator` builds segments of 28 m along +X, one house stop per segment, from primitives (road, markings, curbs, sidewalk slabs, yard, hedges, low-poly trees, lamps) and Kenney models (houses, backdrop towers, parked cars). House models get one of three facade colourmaps (white, peach, brick). The van drives in the lane at z = -1.6; stops are on the -Z side. Each stop has a paved yard in front of the house and a `Pile Center` transform on the sidewalk (radius 1.8 m, no props inside). `KeepAround(stop)` keeps three segments behind (the summary camera looks back down the street) and four ahead; older segments are cleared and rebuilt ahead with new random houses, so the street never ends. Positions grow along +X without a reset; at 28 m per house that is fine for thousands of houses.

### Van

`Van.prefab`: the Kenney `delivery-flat` scaled 1.25. The wheels sit outside the `Body` node; `Body` leans and squashes. `DeliveryVan` does not drive itself: whoever moves its transform (the director's `DriveTo` tween) gets wheel spin, lean and squash for free. Speed and acceleration are measured each frame; lean and squash follow damped springs, so braking dips the nose and the body bounces back. A light engine rumble plays while moving, and the exhaust puffs harder with speed.

`VanCargoBox` lays out the box around an inner volume equal to `Cargo.Size × CellSize`: floor, side and front walls, a tailgate hinged at the floor, four corner posts, side stripes, and a roof lid hinged at the front edge (with a light lining underneath). `CargoBay` sits on the box; its `Origin` is the rear-left inner floor corner (x right, y up, z towards the cab). The cargo interior is left empty for the packing view.

When the box opens, the tailgate folds down flat like a ramp. Shut, it hid half the floor cells from the packing camera (measured: 50% visible at level 0); folded, 100% of floor cells are visible at level 0 and at the largest van.

**Invariant:** `Origin` is under `Body`, so its scale is exactly 1 only when the body is at rest. The director calls `SettleNow()` before `BeginPacking()`; the batch check asserts it. Do not call `DeliveryVan.Pop()` during packing: the squash would move the grid.

### Camera

`CameraRig` moves the one camera between `CameraShot`s with an ease in-out blend; a shot is evaluated every frame, so it keeps tracking a moving van during and after the blend.

- `FollowShot` (chase while driving, overview in summary): fixed world offset from the van, looks at a point near it, optional slow sway.
- `FramingShot` (packing): fixed angle; backs off until all points of interest fit with a margin. The points are the eight inner corners of the box and two rings around the pile, so it fits every van size.

## Tunables

| What | Default | Where |
| --- | --- | --- |
| Drive speed between houses | 4.5 m/s (about 3 s per stop) | `DeliveryDirector._driveSpeed` |
| Lid open / close | 0.8 s OutBack / 0.7 s bounce; lid 108°, tailgate 90° | `DeliveryDirector`, `VanCargoBox` |
| Packing shot | yaw 122°, pitch 50°, FOV 38°, margin 10% / 12% | `DeliveryDirector` |
| Chase shot | offset (-7.5, 4.8, 3.2), FOV 45° | `DeliveryDirector` |
| Overview shot | offset (8.5, 4.6, 4.2), sway 5° over 24 s | `DeliveryDirector` |
| Box grow | 0.9 s OutBack | `DeliveryDirector._growTime` |
| Body spring | 1.7 Hz, damping 0.3, max lean 5°, max squash 8% | `DeliveryVan` |
| Segment length, lane, pile radius | 28 m, 1.6 m, 1.8 m | `StreetGenerator` |
| Fog | linear 35–140 m | `WorldAtmosphere` |
| Post | Neutral tonemap, bloom 0.35, contrast 14, saturation 16, warm white balance, vignette 0.24 | `Art/Rendering/WorldVolumeProfile` |

## Editor tools and checks

- **Azulon Task > World > Rebuild World Assets** (`WorldPrefabBuilder.BuildAll`): materials, sky, volume profile, `Van.prefab`, `World.prefab`. Prefabs are generated; change the builder, not the prefab.
- **Azulon Task > World > Rebuild Sandbox Scene** (`WorldSandboxBuilder.Build`): also writes a temporary config, `Prefabs/World/Sandbox/SandboxGameConfig.asset` (8 items, no prefabs or icons).
- **Batch check** (`WorldSandboxCapture.Run`): enters Play mode in batch mode, stands in for the packing view and the UI (drops furniture on the pile, loads items, presses Deliver, buys upgrades), plays five houses and writes PNGs to `azulon-task-unity/Logs/Shots/`:

```bash
/Applications/UnityEditors/6000.4.5f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath <worktree>/azulon-task-unity -logFile <log> -executeMethod AzulonTask.World.Editor.WorldSandboxCapture.Run
```

No `-quit`: the script exits by itself. Exit code 0 means: the loop finished, the cargo origin was at rest when packing began, the box matched the cargo size right after a last-second upgrade, and at least 90% of floor cells were visible from the packing camera. Grep the log for `CAPTURE`.

Pressing Play in the sandbox by hand stops in the packing phase, because nothing presses Deliver there; the packing view and the UI do that in the main scene.

## Gotchas

- Unity deletes `Temp/` when it exits, so shots go to `Logs/Shots/` (ignored by git).
- `EditorSceneManager.NewScene` unloads unused assets: load an asset again after it before you reference it.
- The editor assembly `AzulonTask.Editor.World` has its own asmdef because it needs the URP assemblies (volume profile, camera data); the shared editor asmdef does not reference them.
- Kenney city buildings face -Z; the generator turns them 180° (`_buildingFrontYaw`).

## Related

- [Architecture](architecture.md)
- [Van packing](../concepts/van-packing.md)
