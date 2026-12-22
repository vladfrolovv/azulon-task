---
title: UI (HUD, packing panel, result, catalogue)
type: system
summary: "One GameUI prefab: soft-pill HUD with an upgrade button, compact packing panel, a small pointer tooltip that never covers the hovered item or the van, short result card, discovery toasts and the catalogue."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Controllers/UI
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Views/UI
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/UI
  - azulon-task-unity/Assets/AzulonTask/Prefabs/UI/GameUI.prefab
  - azulon-task-unity/Assets/AzulonTask/Art/UI/UiTheme.asset
  - azulon-task-unity/Assets/AzulonTask/Scenes/Sandbox_UI.unity
updated: 2026-12-22
status: current
tags: [ui, hud, catalogue, feedback]
---

# UI (HUD, packing panel, result, catalogue)

## Purpose

Keep the screen about the van and the pile. The UI shows only what the player needs to pack well and to see the collection grow. It only reads the game and calls `GameModel`; it never changes state another way ([architecture](architecture.md)).

## Design rules

- **Never cover the van, the cargo grid or the item being looked at.** Fixed pieces sit in the screen corners. The item tooltip floats beside the pointer and picks a free side.
- **One look:** every piece sits on the same soft white rounded pill (`Pill` in the builder, 94-96% opaque), 64 high in the HUD, 24 from the screen edge. No captions; hierarchy comes from size (value biggest, hints smallest and muted).
- **Little text.** Numbers, icons and short labels. No sentences on screen during play.
- **Few screens.** Play, a short result moment over the game, and the catalogue. No separate receipt or upgrade screen.

## How it works

One prefab, `Prefabs/UI/GameUI.prefab`, holds the whole UI. Drop it in a scene and set two references: `GameController` and `PackingStageView`. In `Start`, `GameUiController` reads the model and calls `Bind(model, config, stage)`, which gives every view the same `UiContext` (model, config, stage, theme, sounds, animator).

| Piece | When | What it shows | Listens to |
| --- | --- | --- | --- |
| HUD (`HudView`), top edge, pills 64 high | always | coins pill (coin and count-up, `+N` float); van pill with a yellow `LV n` chip and the van name; the green **Upgrade** pill (object `Buy`: arrow, coin, price) only when `CanBuyUpgrade` is true and the pay has finished counting; catalogue pill at top-right with a star, `found / total` and a thin bar | `Wallet.Changed`, `PhaseChanged`, `CargoUpgraded`, `Collection.Discovered` |
| Packing panel (`PackingPanelView`), bottom-right pill, 340×218 | `Packing` | value of the load if delivered now (`PreviewReceipt().Total`) with the fill percent beside it, a thin fill bar with Tight and Perfect marks, one coloured line of text ("Fill 80% for +15%", "Tight +15%", "Perfect +50%") with a faint "R rotate", the Deliver button | `Cargo.Changed` (refreshed once per frame) |
| Item tooltip (`ItemCardView`), beside the pointer, 320 wide | `Packing`, while an item is hovered or held | icon (NEW tag on it if never delivered), name, rarity, value, size, small rule chips (`RuleChipView`); the first rule's description (it wraps, and the card grows) only while the item is held | `PackingStageView.HoverChanged`, `ItemGrabbed`, `ItemReleased` |
| Toasts (`ToastView`), top-right | on a discovery | "New item!" with the item name and icon | `Collection.Discovered` |
| Result (`ReceiptView`), top-centre card, no backdrop | `Summary` after a delivery | "House N delivered", the total counting up, a stamped grade banner ("Perfect load +50%", stars hang off its ends, confetti on Perfect), "New best!" only on a record, then **Next house** | `GameModel.LastReceipt` |
| Catalogue (`CatalogueView`) | HUD button, `C` or `Tab` (`Esc` closes) | every item in `GameModel.Catalogue`, common to epic: icon, name, rarity, value, size, rules, delivered count; items not delivered show a dark silhouette; `found / total`; a detail panel (`ItemDetailsView`) for the selected item | opened on demand |

Phase routing (`GameUiController.OnPhaseChanged`): the packing panel shows only in `Packing`; the tooltip hides outside it; the result opens in `Summary` only if a delivery happened in this visit (the first `Summary`, before any house, shows nothing); any other phase closes it.

**Tooltip placement** (`ItemCardView.Place`, every frame). It finds the hovered `PackingItemView` (the held one, else the copy nearest the pointer), projects its renderer bounds to the screen, and tries four spots: beside it on the side away from the van, above, below, and the other side. Each spot is clamped inside the screen and under the HUD band, then scored: overlap with the item and with the projected cargo grid cost most, the packing panel next, other pile items a little. The best spot wins and the tooltip glides to it. Editor tools can set `PointerOverride` instead of the mouse.

**Refused placements** get no toast: the packing view already flashes the reason next to the item (`PackingController.Refuse`). The UI only plays the error sound.

## Key types and files

- `UI/GameUiController.cs` — root: binding, phase routing, keys (Input System `Keyboard.current`), confetti, and an EventSystem with `InputSystemUIInputModule` if the scene has none.
- `UI/Core/UiAnimator.cs` — the UI's own animation clock, ticked by `GameUiController.Tick(dt)` with unscaled time. Same `Ease` curves as `Feel/Tween`. A `key` replaces a running animation on the same target; a `tag` groups animations (the receipt sequence) so they can be stopped together. Editor tools tick it by hand to capture any moment.
- `UI/Core/Juice.cs` — pop, appear, fade, slide, shake. `CountUpLabelView` counts numbers with ticks. `FillBarView` stretches a rounded fill. `ConfettiView` pools UI confetti. `ViewPool<T>` reuses list rows.
- `UI/Core/UiTheme.cs` + `Art/UI/UiTheme.asset` — fonts, sprites and every colour (rarity: Common grey, Uncommon green, Rare blue, Epic purple; good, bad, tight, perfect). Views take colours from here, never from literals.
- `UI/Core/UiFormat.cs` — how coins, sizes (`2×1×1`), percents and rule notes are written.
- `UI/Items/ItemCardView.cs` + `RuleChipView.cs` — the hover tooltip. `ItemDetailsView` + `RuleRowView` are the catalogue's longer detail panel.
- `Editor/UI/GameUiPrefabBuilder.cs` — builds the prefab in code and fails if any view reference is empty.
- `Editor/UI/UiAssetsBuilder.cs` — sprite import (9-slice borders), the two static TMP font assets, the theme.
- `Editor/UI/UiSandbox.cs` — builds `Scenes/Sandbox_UI.unity` and renders screenshots.

## Contracts and invariants

- **Views change the game only through `GameModel`:** `Depart()` (Deliver), `TryBuyUpgrade()` (HUD Upgrade button, object `Buy`), `StartHouse()` (Next house). Deliver does nothing unless the phase is `Packing` and the van has items. The headless playtest finds the buttons by these object names.
- **Rules are shown from data only:** chips use `ItemRule.DisplayName`, `Description`, `Icon`; notes use `RuleOutcome.Note` and `Mood`. A new rule needs no UI code.
- **Thresholds come from `GameConfig.Payout`** (Tight mark position and both bonus percents), never from literals.
- **Coins wait for the result:** `Depart()` pays at once, so on `Delivered` the HUD holds its old number and counts up when the result total lands (or when the next house starts). The Upgrade button waits for the same moment.
- **The result moment needs a click.** `CanBuyUpgrade` is true only in `Summary`, so the game never moves on by itself; the player may buy first.
- `Bind` can run again (editor tools rebind to a new model); button listeners and list pools are reused, not doubled.

## Tunables

| What | Default | Where |
| --- | --- | --- |
| Reference resolution, match | 1920×1080, 0.5 | `GameUiController` prefab `CanvasScaler` |
| Tooltip gap, pointer keep-out box, HUD band, follow speed | 18, 140, 112, 16 | `ItemCardView` |
| ToastEntryView lifetime, stagger, max visible | 2.4 s, 0.35 s, 4 | `ToastView` |
| Confetti pieces, duration | 70, 1.8 s | `ConfettiView` |
| Sounds (click, tick, pop, success, error) and volume | Kenney `click-a`, `tap-a`, `click-b`, `switch-a`, `switch-b`; 0.7 | `UiSoundsView` on the prefab root |
| Colours, fonts, sprites | see the asset | `Art/UI/UiTheme.asset` |

## Art and fonts

- Sprites are from the Kenney UI pack (CC0, licence in `Art/UI`), yellow theme. `ui_button_depth`, `ui_rounded`, `ui_circle` and `ui_bar` are white copies (made with ffmpeg) so one sprite can be tinted to any colour.
- Headings and numbers use **Kenney Future**. Descriptions use **Liberation Sans** (from TMP Essentials) for readability, as in the pack's own sample. Kenney Future has no `×` or `·`, so it falls back to the body font for them. Both font assets are static (baked atlas), so Play mode never rewrites them.

## How to rebuild and check

1. Menu **Azulon Task > UI > 1. Prepare assets**, then **2. Build GameUI prefab**, then **3. Build sandbox scene and capture screenshots**.
2. Batch mode: `-executeMethod AzulonTask.Editor.UI.UiBuildMenu.PrepareAssets`, then `-executeMethod AzulonTask.Editor.UI.UiBuildMenu.BuildAll`.
3. Screenshots land in `azulon-task-unity/Logs/Shots/ui_*.png` (git-ignored; Unity deletes `Temp/` on quit). The sandbox drives a session with a temporary config built in code (20 items with Kenney icons), finds a seed whose greedy packing fills the van, and captures: HUD while packing, item tooltip, Perfect fill, result moments, upgrade bought, catalogue, an undelivered item, the next empty house. The real check is the Game scene playtest ([architecture](architecture.md#game-scene)): each house it points at two pile items (the one with the most rules, and the one nearest the packing panel) and fails if the tooltip overlaps the item's screen bounds or the projected cargo grid. Shots use the play-mode screen's aspect so they show what was measured.

## Gotchas

- Rebuilding `GameUI.prefab` gives some objects new file ids, and `Scenes/Gameplay.unity` refers to one of them. Rebuild the scene too, or keep the old ids.
- Batch mode has no Play mode: `Start`/`Update` do not run. The sandbox calls `GameUiController.Bind` and `GameUiController.Tick` itself and switches the canvas to Screen Space Camera so it renders into a RenderTexture.
- `EditorSceneManager.NewScene` unloads in-memory assets with no references, so the sandbox builds its config after creating the scene. The saved scene therefore has no config on its `GameController`; it is a screenshot stage, not a playable scene.
- `AssetDatabase.ImportPackage` does not finish inside a `-quit` batch run, so TMP Essential Resources were extracted from the uGUI package directly (same files and GUIDs).
- The UI does not block world input while the catalogue is open; the packing view should ignore input when `GameUiController.Catalogue.IsOpen` (or when the pointer is over UI).

## Related

- [Architecture](architecture.md)
- [Van packing](../concepts/van-packing.md)
