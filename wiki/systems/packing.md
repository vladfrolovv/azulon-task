---
title: Packing view
type: system
summary: "How items move between the physical pile and the van's 3D grid: pile physics, hover, grab and drag, the landing ghost, drop effects, the grid lines, delivery, and the packing sandbox."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Controllers/Packing
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Packing
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/MeshCopy.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/Juice.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/CameraNudgeView.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/DustPuffView.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/BillboardView.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/Packing
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/Game/PackingCaptureSteps.cs
  - azulon-task-unity/Assets/AzulonTask/Art/Materials/Packing
updated: 2026-12-22
status: current
tags: [packing, interaction, feel]
---

# Packing view

## Purpose

The heart of the game: the player drags 3D furniture from a physical pile into the van's cargo grid and back out. This view shows every item in the world and runs that interaction. It changes the game only through `GameModel` ([architecture](architecture.md)); the rules are in [Van packing](../concepts/van-packing.md).

## How it works

One component, `PackingView`, does it all. It builds its helpers in code, so the scene needs only this one object.

```
PackingView (MonoBehaviour: keeps visuals in step with GameModel events)
  PackingItemView      one per item: Rigidbody, glow, lift, lean, squash, shake, fly, throw
  PileAreaView         lays new items out at rest, throws items back, finds lost ones
  PackingController      hover / press / drag / rotate / release; no input code inside
  PackingInputController  mouse, touch and keys -> PackingController calls
  PlacementGhostView   see-through copy at the landing pose + FootprintMarkerView (lit cells)
  PlacementLabelView   world-space reason text ("Too heavy to stack")
  GroundMarkerView     soft shadow under a held item when it is not over the van
  CargoGridView  glowing cell lines on the floor and walls, plus a soft fill on free floor cells
  DustPuffView, CameraNudgeView (Feel)  landing dust and a small camera thump
```

**An item's life** (`PackingItemState`):

| State | When | Physics |
| --- | --- | --- |
| `Pile` | spawned on `PileItemAdded`, or dropped / thrown back | dynamic Rigidbody, interpolated |
| `Held` | pressed and dragged | kinematic, colliders off, no interpolation |
| `Flying` | flying into its van spot, or thrown back in an arc | kinematic, colliders off, no interpolation |
| `InVan` | sitting exactly on `CargoBayView.ItemPose` | kinematic, colliders on (for picking), no interpolation |
| `Riding` | after `Cargo.Cleared` (delivery) | parented to the van, no interpolation; destroyed on the next `PileReset` |

Interpolation is on only while physics moves the item. On a kinematic body it writes the last physics pose back to the transform every frame, so a held item lagged the pointer and loaded items stayed behind the driving van.

**Pile.** New items are hidden for one frame (so the world view can move `PackingStageView.PileCenter` to the new house). Then `PileAreaView.Settle` lays the batch out at rest: biggest first, each on the first free spot of a sunflower spiral around the pile centre, upright, a quarter turn at random plus a few degrees of jitter, lined up with the pile spot's turn. Footprints (cells plus a small gap) never overlap, spots over something that is not flat ground (more than 0.25 m off the pile height, like the van or a hedge) are skipped, and the bodies start asleep. Each item pops in with a short staggered grow. Its outline copy is built here, hidden, so the first Packing frame only switches outlines on (spawn plus layout took 3 ms in the playtest). Nothing is dropped, so nothing tumbles or pushes its neighbours away, and the physics has nothing to solve at start-up. A grippy, non-bouncy physics material and a capped depenetration speed keep the pile a pile. An item that rolls more than six radii away or falls through the world is laid back on a free spot.

**Pickable outline and hover.** In the `Packing` phase every pile item has a thin orange outline (`PackingLook.Pickable`, alpha-blended, so it shows on the bright sidewalk). `ItemPicker` finds the item really under the pointer. Item colliders are whole cell boxes (a floor lamp has a 0.46 × 0.96 m box), so the nearest collider is often a neighbour's empty box space; in the playtest the old pick named the wrong item at 255 of 768 points over the pile. Now the colliders only give candidates, the ray is tested against each candidate's drawn triangles, and the nearest drawn hit wins (a van wall or the ground in front hides an item). The hovered item gets a thick outline, an additive rim glow, a small pop and a lift. Hover never freezes the body: a falling item under a still pointer used to hang in the air. A van item with something on top glows orange and barely lifts. `PackingStageView.RaiseHoverChanged` fires on every change.

**Grab and drag.** Press picks the item up (`RaiseItemGrabbed`). It follows the pointer on a "carry plane" just above the cargo box top, with smoothing, a slow bob, and a lean in the direction of motion. Right click, `R`, the mouse wheel or a second finger turn it 90°. A grabbed pile item keeps the turn (0° or 90°) closest to how it was lying. Over the van, the item snaps onto its landing cells and floats just above its landing level (`HangHeight` over the floor or stack it lands on), following twice as tightly as elsewhere, so it sits where the pointer is. Its glow turns green or red.

**Landing preview.** Every frame over the van the hand walks the pointer ray down through the box (steps of 0.05 cell) and stops at the first floor or stack top it meets; the footprint is centred on that cell. The old way took the column where the ray met a plane above the box, which under a tilted camera put the cells up to two cells away from the cursor (old: 0 of 12 cells matched in the playtest; now 12 of 12). Then `GameModel.PreviewLoad` → `CargoBayView.ItemPose`. The ghost snaps to that pose in the same frame (with a small pop when it changes cells), green when allowed and red when not. `FootprintMarkerView` shows where it goes: the footprint cells are filled at the landing level (on top of the items below), with a bright outline there and a band around the inside walls at that level. When the item lands on others, a faint copy of the footprint on the floor and corner posts join the two. A refused spot shows its reason as a label above the item.

**Drop.**

| Where | Valid | What happens |
| --- | --- | --- |
| Over the van, from the pile | yes | `TryLoad` → flies into its pose, squash-and-bounce, dust ring, camera nudge |
| Over the van, from the van | yes | `TryMove` → same landing |
| Over the van | no | `RaisePlacementRefused(reason)`, label, shake; a pile item is thrown back to the pile, a van item flies back to its spot |
| Outside the van, from the van | — | `TryUnload`, then as below |
| Outside the van | — | near the pile: let go with the drag speed (a fling); far from it: thrown back in an arc |

Pressing a van item with something on top shakes it and the items on it, shows "Something is on top of it" and raises `PlacementRefused`.

**One visual per item.** `TryLoad`, `TryMove` and `TryUnload` raise a remove event and then an add event with new `PileItemModel` / `PlacedItemModel` objects. The hand wraps those calls in `PackingView.Transfer(item, call)`. While it runs, the remove event keeps the visual and the add event re-binds the same visual. Nothing is destroyed and spawned again mid-drag.

**Moves inside the van.** `TryMove` lifts the item before it checks the new spot, but `PreviewLoad` would count the item's own cells. So at grab time the hand builds a copy of the cargo without the lifted item and previews against that copy.

**Delivery.** On `Cargo.Cleared`, any held item is put down, and the loaded visuals are parented to the `CargoBayView`'s transform. They ride away with the van. `PileReset` (the next `StartHouse`) destroys them and the leftover pile.

**Grid.** `CargoGridView` builds one mesh of soft strips in the bay's local space and moves it to `CargoBayView.Origin` every frame. It is not parented to the van, so the world view may destroy or swap the van. The floor lines are bright, with thicker outer edges. The wall lines fade as they climb. A second mesh fills every free floor cell with a soft tile (`PackingLook.FreeCell`); taken cells stay empty, so free and taken space read at a glance. That mesh rebuilds on `Cargo.Changed`. The grid shows only in `Packing`: it fades in there and out fast (1/8 s) otherwise, so it never shows while the van drives with its lid shut. It rebuilds when the bay or `Cargo.Size` changes (an upgrade). The footprint marker follows the bay the same way. The footprint, free-cell and outline layers use alpha-blended runtime copies of the Soft materials (`FootprintMarkerView.AlphaBlended`): additive light washed out on the bright van floor.

## Key types and files

All under `Scripts/Runtime/Views/Packing/`, except `PackingController`, `PackingInputController` and `PackingSandboxController` in `Scripts/Runtime/Controllers/Packing/`.

- `PackingView` — the component to put in the scene; event sync, `Transfer`, `Bind(model, stage, look)`.
- `ItemPicker` — the pointer pick: colliders for candidates, then a ray-triangle test on the drawn model.
- `PackingController` — the interaction; public `Point`, `Hover`, `Press`, `Grab`, `MoveTo`, `Rotate`, `Release`, `Cancel`, `Tick`, plus `SnapToTarget` / `SimulateSway` for editor shots.
- `PackingItemView` — the visual wrapper: `Item (corner pivot, Rigidbody) → Visual (footprint bottom centre) → Model`. Effects move only `Visual`, so they scale and lean around the footprint centre, not the corner.
- `PackingLook` — a ScriptableObject with the materials, colours and feel numbers (`Art/Materials/Packing/PackingLook.asset`).
- Shaders in `Art/Materials/Packing/`: `Ghost` (fresnel, depth pre-pass), `Rim` (additive fresnel glow), `Outline` (back faces pushed out a fixed number of pixels; `PackingLook.Outline`, material made at run time), `Soft` (line / blob / fill shapes for grid, shadow, dust, label backdrop).
- `Feel/`: `MeshCopy` (mesh copy with one material, for ghost and glow), `Juice` (squash, pop, shake, arc curves), `CameraNudgeView`, `DustPuffView`, `BillboardView`.
- `PackingSandboxController` — sandbox only: calls `BeginPacking` as soon as a house starts.
- Editor (`Scripts/Editor/Packing/`): `PackingSandboxBuilder` (materials, look asset, sandbox items, scene, TMP essentials), `PackingSandboxShots` (renders PNGs), `PackingSandboxChecks` (smoke checks of move, unload and delivery, logged as `CHECK` lines).

## Contracts and invariants

- **Scene wiring:** one `PackingView` with `_context` (GameController), `_stage` (PackingStageView) and `_look` (PackingLook.asset). It binds in `Start` and catches up with the pile and cargo that already exist, because `GameController.Start` runs the first `StartHouse` before other `Start`s.
- `PackingStageView.CargoBay`, `PileCenter` and `Camera` are read every time, never cached, so the world view may swap them at any moment.
- Item prefabs need a collider. The content prefabs carry one `BoxCollider` each (no mesh colliders, no rigidbodies), so a pile costs one box per item. Without one, a box from the renderer bounds is added. Prefab Rigidbodies are removed. An item without a prefab shows a plain box that fills its cells.
- Item models need **Read/Write** on (`isReadable: 1` in the FBX import settings) for `ItemPicker`; the 35 FBX used by `Prefabs/Items` have it. A model without it falls back to its cell-box collider.
- Input is read only in the `Packing` phase and not over uGUI (`EventSystem.IsPointerOverGameObject`). Leaving `Packing` puts a held item down (`Controller.Cancel`).
- The view never changes game state except through `TryLoad`, `TryMove` and `TryUnload`.
- The world-space label uses TextMesh Pro. It needs `Assets/TextMesh Pro` (TMP Essential Resources), which comes from the UI work. Without them the label stays off (one warning) and everything else works. `PackingSandboxBuilder.EnsureTmpEssentials` unpacks them in a fresh checkout. It reads the package file directly, because `AssetDatabase.ImportPackage` finishes too late in batch mode.
- The label is a solid red pill with bold text (`PackingLook.LabelFont`, `PackingLook.Refusal`, copied from `UiTheme` by `PackingSandboxBuilder.BuildLook`). Its size is a fraction of the screen height, it is moved inside the screen edges, and it draws over everything (`ZTest Always`). It is part of the 3D scene, so colour grading turns its white text slightly cream.

## Tunables

`PackingLook` asset: colours (valid, invalid, hover, blocked, grid, pickable outline, free cell), outline widths (`PickableOutlineWidth`, `HoverOutlineWidth`, pixels at 1080p), `CarryHeight`, `HangHeight`, `FollowTime`, `MaxTilt`, `TiltPerSpeed`, `HoverLift`, `FlyTime`, `SquashAmount`, `NudgeStrength`. Pile layout (spiral step 0.2 m, gap 0.08 m, ±5° jitter) and throw arcs are in `PileAreaView` code.

## Sandbox

`Scenes/Sandbox_Packing.unity`: a placeholder van (an open box with a `CargoBayView`), a pile spot, a `GameController` with a sandbox `GameConfig`, and 15 sandbox items wrapped from `Art/Kenney/Furniture`. All of them live in `Prefabs/Packing/Sandbox/`; the real items come from the content work. Rebuild: menu **Azulon Task › Packing › Build Sandbox**. To render shots in batch mode:

```bash
PACKING_SHOTS_DIR=/some/folder Unity -batchmode -quit -projectPath azulon-task-unity -executeMethod AzulonTask.Editor.Packing.PackingSandboxShots.Render
```

It renders the settled pile, hover, a green ghost, a red ghost with its reason, a half-packed van and a blocked lift. Then it runs `PackingSandboxChecks`: a move inside the van, a drop back on the item's own cells, an unload, a delivery and the next house. Unity empties `Temp/` when it quits, so point `PACKING_SHOTS_DIR` outside it.

## Gotchas

- Never interpolate a kinematic Rigidbody that code or a parent moves: the interpolation pass puts the old physics pose back every frame. In the playtest a riding item with interpolation on drifted 6.5 m from its van spot; the others stayed at 0.000 m.
- Never make a pile item kinematic on hover: the hovered item may be in the air.
- The game-scene playtest (`GameSceneCapture`) drives the hand through `PackingCaptureSteps` (Editor/Game): hover, drag over the van, drop, take out, and it logs `PLAYTEST packing` lines (pile speed and overlaps, worst start-up frame, ghost offset, fall under a still pointer, drift of riding items). It turns `PackingView.ReadInput` off while it drives the hand.

- In batch mode, the first camera render comes out unlit and shaders compile async. The shot tool turns off async compilation and throws away one warm-up frame.
- `EditorSceneManager.NewScene` unloads unused assets. Save assets first and load references again after it, or scene fields end up empty.
- Tweens, `Update` and `LateUpdate` do not run outside Play mode. Editor tools call `PackingView.FinishAnimations()` to jump to the end, `Physics.SyncTransforms()` before raycasts, and `BillboardView.Face()` after moving the camera.
- A TextMeshPro component added to an inactive object gets no font, and `GetPreferredValues` then throws. Add it while active and set `font` explicitly.
- A ballistic physics throw out of the van hits the van wall and falls back in. That is why throws are a scripted arc (colliders off) that hands over to physics at the end.

## Related

- [Architecture](architecture.md)
- [Van packing](../concepts/van-packing.md)
