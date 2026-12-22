---
title: Architecture
type: system
summary: "How the van packing game is built: the Core assembly (rules, no scene objects), the Presentation assembly (world, packing, UI views), the contracts between them, folders, and how to add items and behaviours."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Core/Session/GameSession.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Core/AzulonTask.Core.asmdef
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/AzulonTask.Presentation.asmdef
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/App
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/CargoBay.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/World/PackingStage.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/Feel/Tween.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/Game
updated: 2026-12-22
status: current
tags: [architecture, contracts]
---

# Architecture

## Purpose

Keep game rules apart from scene objects, so the rules can be tested and the views can change freely. The player-facing design is in [Van packing](../concepts/van-packing.md).

## How it works

```
AzulonTask.Core          (plain C# + ScriptableObject data; no MonoBehaviours, no scene)
  Items      ItemDefinition, ItemRule (+ Rules/), ItemCatalogue, Rarity, RuleOutcome
  Cargo      CargoGrid (3D grid, drop-to-rest placement), PlacedItem, PlacementResult/Check/Query
  Economy    Wallet, PayoutCalculator, DeliveryReceipt, PayoutSettings
  Progress   ProgressData, CollectionLog, VanUpgradeTrack, IProgressStorage (+ JSON file, memory)
  Session    GameSession (facade), GamePhase, GameConfig, PileGenerator, PileSettings, PileItem

AzulonTask.Presentation  (MonoBehaviours; references Core, never the other way)
  App        GameContext: creates the GameSession from GameConfig, starts the first house
  World      CargoBay (grid ↔ world mapping), city, van, camera, delivery director
  Packing    pile physics, grab / drag / drop, ghost preview, grid visuals
  UI         HUD, catalogue, receipt, upgrade shop (uGUI + TextMeshPro)
  Feel       Tween + Ease (our own; no DOTween), shared juice helpers

AzulonTask.Editor        editor tools (content baking, scene building)
AzulonTask.Tests.EditMode  NUnit tests of Core
```

Flow of one house (`GameSession.Phase`):

| Phase | Who moves it on | What views do |
| --- | --- | --- |
| `Arriving` | `GameSession.StartHouse()` (first house: `GameContext.Start`; later: the UI "Next house" button) | World drives the van in, spawns the pile, opens the roof, then calls `BeginPacking()` |
| `Packing` | `BeginPacking()` | Packing input is live; UI shows HUD and the Deliver button, which calls `Depart()` |
| `Departing` | `Depart()` | Pay is credited and the cargo is cleared (`CargoGrid.Cleared`, not `ItemRemoved`). Packing view keeps the item visuals parented to the van; world closes the roof, drives off, then calls `CompleteDeparture()` |
| `Summary` | `CompleteDeparture()` | UI shows the receipt count-up and the upgrade shop; "Next house" calls `StartHouse()` |

### Game scene

`Assets/AzulonTask/Scenes/Gameplay.unity` is the scene the player runs and the only scene in the build. Do not edit it by hand: menu **Azulon Task > Build Game Scene** (`GameSceneBuilder`) rebuilds it from `GameContext` with the real `Content/GameConfig`, one `PackingStage`, `World.prefab`, a `PackingView` and `GameUI.prefab`. The sandbox scenes (`Sandbox_World`, `Sandbox_Packing`, `Sandbox_UI`) stay for working on one view alone; their stand-in items live outside `Content` and never reach the real catalogue.

Headless playtest (no screen control needed): `GameSceneCapture` rebuilds the scene, turns off `GameContext._saveProgress` for the run (fresh start in memory; the player's save is never read or written), enters Play mode in batch, plays three houses through the real Deliver, Buy (HUD upgrade button) and Next house buttons, points at two pile items each house and fails if the item tooltip overlaps the hovered item or the projected cargo grid, saves PNGs with the UI to `Logs/Shots/Game`, and exits 1 on any error in the console. Run it on a copy of the project or a worktree when the Editor is open on the main checkout:

```
Unity -batchmode -projectPath <copy>/azulon-task-unity -executeMethod AzulonTask.Editor.Game.GameSceneCapture.Run -logFile <log>
```

No `-quit` and no `-nographics` (it renders). The UI ticks on real time, so the script waits for buttons rather than for fixed game time.

**Web build.** `WebBuild` (menu **Azulon Task > Build Web (WebGL)**, batch `-buildTarget WebGL -executeMethod AzulonTask.Editor.Game.WebBuild.Run -webOut <folder>`) rebuilds Gameplay.unity and builds WebGL with the PC quality look (soft shadows, SSAO, 4x MSAA) and a small download (about 12 MB): gzip with decompression fallback, because GitHub Pages sends no `Content-Encoding`. It changes project settings for the build only and puts them back afterwards. If Unity crashes in the middle, nothing is put back, so build in a copy and check git. Extra lights are off in the web build: a lamp added to the scene will not show there, because the extra-light shader code made a frame take 43 ms. `link.xml` keeps `CapsuleCollider`. The published copy lives in the `azulon-task-demo` repo (`play/Build`) and runs on the landing page itself.

**Gameplay video.** `GameVideoCapture` (batch `-executeMethod AzulonTask.Editor.Game.GameVideoCapture.Run -videoOut <file.mp4>`, no `-quit`, no `-nographics`, only in a copy of the project) renders offline: `Time.captureFramerate` is 60 and each game frame is written exactly once, so the video cannot stutter however slow the rendering is. It switches `GameUI` off and calls its `Tick` with game time, so the UI and the game share one clock. A scripted player plays two houses at 3840x2160, shows one refused spot and buys two upgrades. `<video>.beats.txt` lists the frame number of every moment. Options: `-videoSeed`, `-videoLayout`, `-videoSeconds`, `-ffmpeg`. It reads private fields of `PackingHand` and `DeliveryDirector` by name, so a rename breaks it at run time.

**Landing pictures.** `LandingRenders` (menu **Azulon Task > Content > Render Landing Pictures**, batch `-executeMethod AzulonTask.Editor.Content.LandingRenders.Render -landingOut <folder>`, needs `cwebp`) draws every item, the four van levels, a packed van and the "how an item is made" steps on transparency, plus `items.json`.

## Key types and files

- `GameSession` — the only object views talk to. Methods: `StartHouse`, `BeginPacking`, `PreviewLoad`, `TryLoad`, `TryUnload`, `TryMove`, `Depart`, `CompleteDeparture`, `TryBuyUpgrade`, `PreviewReceipt`. Events: `PhaseChanged`, `PileItemAdded/Removed`, `PileReset`, `Delivered`, `CargoUpgraded`; plus `Cargo.ItemPlaced/ItemRemoved/Cleared/Changed`, `Wallet.Changed`, `Collection.Discovered`.
- `CargoGrid.Evaluate(item, column, rotated)` — where the item lands if dropped over a column (x, z) and whether it may stay, with a reason. Use it for the ghost preview every frame; it is cheap.
- `CargoBay` — sits on the van. `Origin` is the bottom-left-back corner of cell (0,0,0); x = Origin.right, y = up, z = forward. `ItemPose(...)` gives the world pose of an item; `TryGetColumn(...)` turns a pointer hit into a grid column.
- `PackingStage` — one per scene; the meeting point of the views. World keeps `CargoBay`, `PileCenter`/`PileRadius` and `Camera` current; packing raises `HoverChanged`, `ItemGrabbed`, `ItemReleased`, `PlacementRefused`; UI listens.
- `GameContext` — scene entry point; views hold a serialized reference and read `Session` in `Start`.

## Contracts and invariants

- **Core never references Presentation or scene objects.** Enforced by the asmdef references.
- **Item prefab contract:** pivot at the bottom-left-back corner of the unrotated footprint; the model spans `+X` (width), `+Y` (height), `+Z` (depth) and fits inside `Size × CargoBay.DefaultCellSize`. Prefab has a collider. Rotation is 90° around Y only.
- **Views never change state directly.** They call `GameSession` and react to events.
- Only `GameSession` changes phases; the world view only calls `BeginPacking` and `CompleteDeparture`.
- Cargo can be resized (upgrade) only while empty, which holds in `Summary`.

## Tunables

All in assets under `Assets/AzulonTask/Content/`: items, rules, `ItemCatalogue`, `VanUpgradeTrack`, `PayoutSettings`, `PileSettings`, `GameConfig`. Numbers: [Van packing § Numbers](../concepts/van-packing.md#numbers).

## How to add content

- **New item:** Create > Azulon Task > Item, fill the fields, set its prefab and icon, add rules; it joins the catalogue automatically (catalogue collection tool) and appears in piles.
- **New behaviour:** subclass `ItemRule`, override `CheckPlacement` (refuse a spot) and/or `Evaluate` (change pay), add `[CreateAssetMenu]`, create the asset, add it to items. No other code changes.

## Folders

- Code: `Assets/AzulonTask/Scripts/{Runtime/Core, Runtime/Presentation, Editor}`; tests: `Assets/AzulonTask/Tests/EditMode`.
- Data: `Assets/AzulonTask/Content/{Items, Rules, Settings}`.
- Art: `Assets/AzulonTask/Art/Kenney/{Furniture, Vehicles, City, Shop, Arcade, Icons}` (CC0, licences next to them). Raw packs are unpacked, gitignored, in `art-src/` of the main checkout.
- Prefabs: `Assets/AzulonTask/Prefabs/{Items, World, UI}`.

## Gotchas

- Unity is often open on the main checkout; batch mode cannot open the same project. Run batch mode in a git worktree.
- First import of a fresh checkout logs ShaderGraph `GUID` compile errors from the package cache; they are transient and the run still passes.

## Related

- [Van packing](../concepts/van-packing.md)
- [Overview](../overview.md)
