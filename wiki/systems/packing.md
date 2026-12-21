---
title: Packing view
type: system
summary: "How items move between the physical pile and the van's 3D grid: pile physics, hover, grab and drag, the landing ghost, drop effects, the grid lines, delivery, and the packing sandbox."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Packing
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/MeshCopy.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/Juice.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/CameraNudge.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/DustPuff.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/Billboard.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/Packing
  - azulon-task-unity/Assets/AzulonTask/Art/Materials/Packing
updated: 2026-12-21
status: current
tags: [packing, interaction, feel]
---

# Packing view

## Purpose

The heart of the game: the player drags 3D furniture from a physical pile into the van's cargo grid and back out. This view shows every item in the world and runs that interaction. It changes the game only through `GameSession` ([architecture](architecture.md)); the rules are in [Van packing](../concepts/van-packing.md).

## How it works

One component, `PackingView`, does it all. It builds its helpers in code, so the scene needs only this one object.

```
PackingView (MonoBehaviour: keeps visuals in step with GameSession events)
  PackingItem      one per item: Rigidbody, glow, lift, lean, squash, shake, fly, throw
  PileArea         drops new items onto the pile, throws items back, finds lost ones
  PackingHand      hover / press / drag / rotate / release; no input code inside
  PackingPointerInput  mouse, touch and keys -> PackingHand calls
  PlacementGhost   see-through copy at the landing pose + FootprintMarker (lit cells)
  PlacementLabel   world-space reason text ("Too heavy to stack")
  GroundMarker     soft shadow under a held item when it is not over the van
  CargoGridVisual  glowing cell lines on the floor and walls of the cargo box
  DustPuff, CameraNudge (Feel)  landing dust and a small camera thump
```

**An item's life** (`PackingItemState`):

| State | When | Physics |
| --- | --- | --- |
| `Pile` | spawned on `PileItemAdded`, or dropped / thrown back | dynamic Rigidbody |
| `Held` | pressed and dragged | kinematic, colliders off |
| `Flying` | flying into its van spot, or thrown back in an arc | kinematic, colliders off |
| `InVan` | sitting exactly on `CargoBay.ItemPose` | kinematic, colliders on (for picking) |
| `Riding` | after `Cargo.Cleared` (delivery) | parented to the van; destroyed on the next `PileReset` |

**Pile.** New items wait one frame (so the world view can move `PackingStage.PileCenter` to the new house), then drop from a small height on a sunflower spiral inside `PileRadius`, with a random tilt and spin, and tumble together. A grippy, non-bouncy physics material keeps the pile a pile. Items that roll more than six radii away or fall through the world are dropped back onto the pile.

**Hover.** A raycast finds the `PackingItem` under the pointer (`GetComponentInParent`, no layers needed). The item gets an additive rim glow and lifts a little; pile items hold still while hovered. A van item with something on top glows orange and barely lifts. `PackingStage.RaiseHoverChanged` fires on every change.

**Grab and drag.** Press picks the item up (`RaiseItemGrabbed`). It follows the pointer on a "carry plane" just above the cargo box top, with smoothing, a slow bob, and a lean in the direction of motion. Right click, `R`, the mouse wheel or a second finger turn it 90°. A grabbed pile item keeps the turn (0° or 90°) closest to how it was lying. Over the van, the item snaps over its landing cells and hangs just above the box. Its glow turns green or red.

**Landing preview.** Every frame over the van: `CargoBay.TryGetColumn` → `GameSession.PreviewLoad` → `CargoBay.ItemPose`. The ghost glides to that pose, green when allowed and red when not. The footprint cells light up on the floor, with an outline at the landing height and corner posts when the item lands on top of others. A refused spot shows its reason as a label above the item.

**Drop.**

| Where | Valid | What happens |
| --- | --- | --- |
| Over the van, from the pile | yes | `TryLoad` → flies into its pose, squash-and-bounce, dust ring, camera nudge |
| Over the van, from the van | yes | `TryMove` → same landing |
| Over the van | no | `RaisePlacementRefused(reason)`, label, shake; a pile item is thrown back to the pile, a van item flies back to its spot |
| Outside the van, from the van | — | `TryUnload`, then as below |
| Outside the van | — | near the pile: let go with the drag speed (a fling); far from it: thrown back in an arc |

Pressing a van item with something on top shakes it and the items on it, shows "Something is on top of it" and raises `PlacementRefused`.

**One visual per item.** `TryLoad`, `TryMove` and `TryUnload` raise a remove event and then an add event with new `PileItem` / `PlacedItem` objects. The hand wraps those calls in `PackingView.Transfer(item, call)`. While it runs, the remove event keeps the visual and the add event re-binds the same visual. Nothing is destroyed and spawned again mid-drag.

**Moves inside the van.** `TryMove` lifts the item before it checks the new spot, but `PreviewLoad` would count the item's own cells. So at grab time the hand builds a copy of the cargo without the lifted item and previews against that copy.

**Delivery.** On `Cargo.Cleared`, any held item is put down, and the loaded visuals are parented to the `CargoBay`'s transform. They ride away with the van. `PileReset` (the next `StartHouse`) destroys them and the leftover pile.

**Grid.** `CargoGridVisual` builds one mesh of soft strips in the bay's local space and moves it to `CargoBay.Origin` every frame. It is not parented to the van, so the world view may destroy or swap the van. The floor lines are bright, with thicker outer edges. The wall lines fade as they climb. The grid fades in while `Arriving` / `Packing` and out otherwise. It rebuilds when the bay or `Cargo.Size` changes (an upgrade). The footprint marker follows the bay the same way.

## Key types and files

All under `Scripts/Runtime/Presentation/Packing/` unless noted.

- `PackingView` — the component to put in the scene; event sync, `Transfer`, `Bind(session, stage, look)`.
- `PackingHand` — the interaction; public `Point`, `Hover`, `Press`, `Grab`, `MoveTo`, `Rotate`, `Release`, `Cancel`, `Tick`, plus `SnapToTarget` / `SimulateSway` for editor shots.
- `PackingItem` — the visual wrapper: `Item (corner pivot, Rigidbody) → Visual (footprint bottom centre) → Model`. Effects move only `Visual`, so they scale and lean around the footprint centre, not the corner.
- `PackingLook` — a ScriptableObject with the materials, colours and feel numbers (`Art/Materials/Packing/PackingLook.asset`).
- Shaders in `Art/Materials/Packing/`: `Ghost` (fresnel, depth pre-pass), `Rim` (additive fresnel glow), `Soft` (line / blob / fill shapes for grid, shadow, dust, label backdrop).
- `Feel/`: `MeshCopy` (mesh copy with one material, for ghost and glow), `Juice` (squash, pop, shake, arc curves), `CameraNudge`, `DustPuff`, `Billboard`.
- `PackingSandboxStarter` — sandbox only: calls `BeginPacking` as soon as a house starts.
- Editor (`Scripts/Editor/Packing/`): `PackingSandboxBuilder` (materials, look asset, sandbox items, scene, TMP essentials), `PackingSandboxShots` (renders PNGs), `PackingSandboxChecks` (smoke checks of move, unload and delivery, logged as `CHECK` lines).

## Contracts and invariants

- **Scene wiring:** one `PackingView` with `_context` (GameContext), `_stage` (PackingStage) and `_look` (PackingLook.asset). It binds in `Start` and catches up with the pile and cargo that already exist, because `GameContext.Start` runs the first `StartHouse` before other `Start`s.
- `PackingStage.CargoBay`, `PileCenter` and `Camera` are read every time, never cached, so the world view may swap them at any moment.
- Item prefabs need a collider. Without one, a box from the renderer bounds is added. Prefab Rigidbodies are removed. An item without a prefab shows a plain box that fills its cells.
- Input is read only in the `Packing` phase and not over uGUI (`EventSystem.IsPointerOverGameObject`). Leaving `Packing` puts a held item down (`Hand.Cancel`).
- The view never changes game state except through `TryLoad`, `TryMove` and `TryUnload`.
- The world-space label uses TextMesh Pro. It needs `Assets/TextMesh Pro` (TMP Essential Resources), which comes from the UI work. Without them the label stays off (one warning) and everything else works. `PackingSandboxBuilder.EnsureTmpEssentials` unpacks them in a fresh checkout. It reads the package file directly, because `AssetDatabase.ImportPackage` finishes too late in batch mode.
- The label draws over everything (`ZTest Always`) and turns with the camera, so it reads level on screen.

## Tunables

`PackingLook` asset: colours (valid, invalid, hover, blocked, grid), `CarryHeight`, `HangHeight`, `FollowTime`, `MaxTilt`, `TiltPerSpeed`, `HoverLift`, `FlyTime`, `SquashAmount`, `NudgeStrength`. Pile spread and throw arcs are in `PileArea` code.

## Sandbox

`Scenes/Sandbox_Packing.unity`: a placeholder van (an open box with a `CargoBay`), a pile spot, a `GameContext` with a sandbox `GameConfig`, and 15 sandbox items wrapped from `Art/Kenney/Furniture`. All of them live in `Prefabs/Packing/Sandbox/`; the real items come from the content work. Rebuild: menu **Azulon Task › Packing › Build Sandbox**. To render shots in batch mode:

```bash
PACKING_SHOTS_DIR=/some/folder Unity -batchmode -quit -projectPath azulon-task-unity -executeMethod AzulonTask.Editor.Packing.PackingSandboxShots.Render
```

It renders the settled pile, hover, a green ghost, a red ghost with its reason, a half-packed van and a blocked lift. Then it runs `PackingSandboxChecks`: a move inside the van, a drop back on the item's own cells, an unload, a delivery and the next house. Unity empties `Temp/` when it quits, so point `PACKING_SHOTS_DIR` outside it.

## Gotchas

- In batch mode, the first camera render comes out unlit and shaders compile async. The shot tool turns off async compilation and throws away one warm-up frame.
- `EditorSceneManager.NewScene` unloads unused assets. Save assets first and load references again after it, or scene fields end up empty.
- Tweens, `Update` and `LateUpdate` do not run outside Play mode. Editor tools call `PackingView.FinishAnimations()` to jump to the end, `Physics.SyncTransforms()` before raycasts, and `Billboard.Face()` after moving the camera.
- A TextMeshPro component added to an inactive object gets no font, and `GetPreferredValues` then throws. Add it while active and set `font` explicitly.
- A ballistic physics throw out of the van hits the van wall and falls back in. That is why throws are a scripted arc (colliders off) that hands over to physics at the end.

## Related

- [Architecture](architecture.md)
- [Van packing](../concepts/van-packing.md)
