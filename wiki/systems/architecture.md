---
title: Architecture
type: system
summary: "How the van packing game is built: the Models assembly (rules, no scene objects), the Presentation assembly (controllers and views), the contracts between them, folders, and how to add items and behaviours."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Models/Game/GameModel.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Models/AzulonTask.Models.asmdef
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/AzulonTask.Presentation.asmdef
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Controllers/App
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/World/CargoBayView.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/World/PackingStageView.cs
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/Feel/Tween.cs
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
AzulonTask.Models          (plain C# + ScriptableObject data; no MonoBehaviours, no scene)
  Items      ItemModel, ItemRule (+ Rules/), CatalogueModel, Rarity, RuleOutcome
  Cargo      CargoModel (3D grid, drop-to-rest placement), PlacedItemModel, PlacementResult/Check/Query
  Economy    WalletModel, PayoutCalculator, ReceiptModel, PayoutSettings
  Progress   ProgressModel, CollectionModel, VanUpgradeModel, IProgressStorage (+ JSON file, memory)
  Game       GameModel (facade), GamePhase, GameConfig, PileGenerator, PileSettings, PileItemModel

AzulonTask.Presentation  (references Models, never the other way)
  Controllers/
    App      GameController: creates the GameModel from GameConfig, starts the first house
    World    DeliveryController: drives each phase (arrive, open, close, leave)
    Packing  PackingController: grab / drag / turn / drop; PackingInputController: mouse, touch, keys
    UI       GameUiController: binds the UI views and picks what each phase shows
  Views/
    World    CargoBayView (grid ↔ world mapping), PackingStageView, street, van, camera
    Packing  PackingView, pile physics, ghost preview, grid
    UI       HUD, catalogue, receipt, upgrade button (uGUI + TextMeshPro)
    Feel     Tween + Ease (our own; no DOTween), shared juice helpers

AzulonTask.Editor        editor tools (content baking, scene building)
AzulonTask.Tests.EditMode  NUnit tests of Models
```

Flow of one house (`GameModel.Phase`):

| Phase | Who moves it on | What views do |
| --- | --- | --- |
| `Arriving` | `GameModel.StartHouse()` (first house: `GameController.Start`; later: the UI "Next house" button) | World drives the van in, spawns the pile, opens the roof, then calls `BeginPacking()` |
| `Packing` | `BeginPacking()` | Packing input is live; UI shows HUD and the Deliver button, which calls `Depart()` |
| `Departing` | `Depart()` | Pay is credited and the cargo is cleared (`CargoModel.Cleared`, not `ItemRemoved`). Packing view keeps the item visuals parented to the van; world closes the roof, drives off, then calls `CompleteDeparture()` |
| `Summary` | `CompleteDeparture()` | UI shows the receipt count-up and the upgrade shop; "Next house" calls `StartHouse()` |

### Game scene

`Assets/AzulonTask/Scenes/Gameplay.unity` is the scene the player runs and the only scene in the build. Do not edit it by hand: menu **Azulon Task > Build Game Scene** (`GameSceneBuilder`) rebuilds it from `GameController` with the real `Content/GameConfig`, one `PackingStageView`, `World.prefab`, a `PackingView` and `GameUI.prefab`. The sandbox scenes (`Sandbox_World`, `Sandbox_Packing`, `Sandbox_UI`) stay for working on one view alone; their stand-in items live outside `Content` and never reach the real catalogue.

Headless playtest (no screen control needed): `GameSceneCapture` rebuilds the scene, turns off `GameController._saveProgress` for the run (fresh start in memory; the player's save is never read or written), enters Play mode in batch, plays three houses through the real Deliver, Buy (HUD upgrade button) and Next house buttons, points at two pile items each house and fails if the item tooltip overlaps the hovered item or the projected cargo grid, saves PNGs with the UI to `Logs/Shots/Game`, and exits 1 on any error in the console. Run it on a copy of the project or a worktree when the Editor is open on the main checkout:

```
Unity -batchmode -projectPath <copy>/azulon-task-unity -executeMethod AzulonTask.Editor.Game.GameSceneCapture.Run -logFile <log>
```

No `-quit` and no `-nographics` (it renders). The UI ticks on real time, so the script waits for buttons rather than for fixed game time.

**Web build.** `WebBuild` (menu **Azulon Task > Build Web (WebGL)**, batch `-buildTarget WebGL -executeMethod AzulonTask.Editor.Game.WebBuild.Run -webOut <folder>`) rebuilds Gameplay.unity and builds WebGL with the PC quality look (soft shadows, SSAO, 4x MSAA) and a small download (about 12 MB): gzip with decompression fallback, because GitHub Pages sends no `Content-Encoding`. It changes project settings for the build only and puts them back afterwards. If Unity crashes in the middle, nothing is put back, so build in a copy and check git. Extra lights are off in the web build: a lamp added to the scene will not show there, because the extra-light shader code made a frame take 43 ms. `link.xml` keeps `CapsuleCollider`: `StreetView` makes cylinders with `CreatePrimitive`, which adds that collider in code, and no asset holds one, so the build would strip it. The published copy lives in the `azulon-task-demo` repo (`play/Build`) and runs on the landing page itself.

**Gameplay video.** `GameVideoCapture` (batch `-executeMethod AzulonTask.Editor.Game.GameVideoCapture.Run -videoOut <file.mp4>`, no `-quit`, no `-nographics`, only in a copy of the project) renders offline: `Time.captureFramerate` is 60 and each game frame is written exactly once, so the video cannot stutter however slow the rendering is. It switches `GameUiController` off and calls its `Tick` with game time, so the UI and the game share one clock. A scripted player plays two houses at 3840x2160, shows one refused spot and buys two upgrades. `<video>.beats.txt` lists the frame number of every moment. Options: `-videoSeed`, `-videoLayout`, `-videoSeconds`, `-ffmpeg`. It reads private fields of `PackingController` and `DeliveryController` by name, so a rename breaks it at run time.

**Landing pictures.** `LandingRenders` (menu **Azulon Task > Content > Render Landing Pictures**, batch `-executeMethod AzulonTask.Editor.Content.LandingRenders.Render -landingOut <folder>`, needs `cwebp`) draws every item, the four van levels, a packed van and the "how an item is made" steps on transparency, plus `items.json`.

## Key types and files

- `GameModel` — the only object views talk to. Methods: `StartHouse`, `BeginPacking`, `PreviewLoad`, `TryLoad`, `TryUnload`, `TryMove`, `Depart`, `CompleteDeparture`, `TryBuyUpgrade`, `PreviewReceipt`. Events: `PhaseChanged`, `PileItemAdded/Removed`, `PileReset`, `Delivered`, `CargoUpgraded`; plus `Cargo.ItemPlaced/ItemRemoved/Cleared/Changed`, `Wallet.Changed`, `Collection.Discovered`.
- `CargoModel.Evaluate(item, column, rotated)` — where the item lands if dropped over a column (x, z) and whether it may stay, with a reason. Use it for the ghost preview every frame; it is cheap.
- `CargoBayView` — sits on the van. `Origin` is the bottom-left-back corner of cell (0,0,0); x = Origin.right, y = up, z = forward. `ItemPose(...)` gives the world pose of an item; `TryGetColumn(...)` turns a pointer hit into a grid column.
- `PackingStageView` — one per scene; the meeting point of the views. World keeps `CargoBayView`, `PileCenter`/`PileRadius` and `Camera` current; packing raises `HoverChanged`, `ItemGrabbed`, `ItemReleased`, `PlacementRefused`; UI listens.
- `GameController` — scene entry point; views hold a serialized reference and read `Model` in `Start`.

## Contracts and invariants

- **Models never reference controllers, views or scene objects.** Enforced by the asmdef references. Models still use `UnityEngine` value types and ScriptableObjects.
- **Three views still call `GameModel` themselves:** `PackingPanelView` (`Depart`), `HudView` (`TryBuyUpgrade`) and `ReceiptView` (`StartHouse`). They do not go through a controller.
- **Names show the role.** State and data the game reads end in `Model`, things drawn or heard end in `View`, input and flow end in `Controller`. Left without a suffix on purpose: settings assets (`GameConfig`, `PackingLook`, `UiTheme`), enums and small value structs, `ItemRule` and its subclasses, services that hold no game state (`PayoutCalculator`, `PileGenerator`, `IProgressStorage`), camera shots and helpers (`Tween`, `Juice`, `LineMesh`). Asset, prefab and scene object names did not change.
- **No code comments.** Names and small types explain the code; reasons live on these pages.
- **Item prefab contract:** pivot at the bottom-left-back corner of the unrotated footprint; the model spans `+X` (width), `+Y` (height), `+Z` (depth) and fits inside `Size × CargoBayView.DefaultCellSize`. Prefab has a collider. Rotation is 90° around Y only.
- **Views never change state directly.** They call `GameModel` and react to events.
- Only `GameModel` changes phases; the world view only calls `BeginPacking` and `CompleteDeparture`.
- Cargo can be resized (upgrade) only while empty, which holds in `Summary`.

## Tunables

All in assets under `Assets/AzulonTask/Content/`: items, rules, `ItemCatalogue`, `VanUpgradeTrack`, `PayoutSettings`, `PileSettings`, `GameConfig`. Numbers: [Van packing § Numbers](../concepts/van-packing.md#numbers).

## How to add content

- **New item:** Create > Azulon Task > Item, fill the fields, set its prefab and icon, add rules; it joins the catalogue automatically (catalogue collection tool) and appears in piles.
- **New behaviour:** subclass `ItemRule`, override `CheckPlacement` (refuse a spot) and/or `Evaluate` (change pay), add `[CreateAssetMenu]`, create the asset, add it to items. No other code changes.

## Folders

- Code: `Assets/AzulonTask/Scripts/{Runtime/Models, Runtime/Controllers, Runtime/Views, Editor}`; tests: `Assets/AzulonTask/Tests/EditMode`.
- Data: `Assets/AzulonTask/Content/{Items, Rules, Settings}`.
- Art: `Assets/AzulonTask/Art/Kenney/{Furniture, Vehicles, City, Shop, Arcade, Icons}` (CC0, licences next to them). Raw packs are unpacked, gitignored, in `art-src/` of the main checkout.
- Prefabs: `Assets/AzulonTask/Prefabs/{Items, World, UI}`.

## Gotchas

- Unity is often open on the main checkout; batch mode cannot open the same project. Run batch mode in a git worktree.
- First import of a fresh checkout logs ShaderGraph `GUID` compile errors from the package cache; they are transient and the run still passes.

## Related

- [Van packing](../concepts/van-packing.md)
- [Overview](../overview.md)
