---
title: UI (HUD, packing panel, receipt, catalogue)
type: system
summary: "Everything the player reads: one GameUI prefab with HUD, packing panel, item card, toasts, receipt with van upgrade, and catalogue; how it is built in code, animated and checked with screenshots."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/UI
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/UI
  - azulon-task-unity/Assets/AzulonTask/Prefabs/UI/GameUI.prefab
  - azulon-task-unity/Assets/AzulonTask/Art/UI/UiTheme.asset
  - azulon-task-unity/Assets/AzulonTask/Scenes/Sandbox_UI.unity
updated: 2026-12-21
status: current
tags: [ui, hud, catalogue, feedback]
---

# UI (HUD, packing panel, receipt, catalogue)

## Purpose

Show the player every action, state change and step of progress, clearly and with juice. The UI only reads the game and calls `GameSession`; it never changes state another way ([architecture](architecture.md)).

## How it works

One prefab, `Prefabs/UI/GameUI.prefab`, holds the whole UI. Drop it in a scene and set two references: `GameContext` and `PackingStage`. In `Start`, `GameUI` reads the session and calls `Bind(session, config, stage)`, which gives every view the same `UiContext` (session, config, stage, theme, sounds, animator).

| Screen | When | What it shows | Listens to |
| --- | --- | --- | --- |
| HUD (`HudView`) | always | coins with count-up, pop and a `+N` float; house number; van name and level; catalogue button with `found / total` and a bar | `Wallet.Changed`, `PhaseChanged`, `CargoUpgraded`, `Collection.Discovered` |
| Packing panel (`PackingPanelView`) | `Packing` | pay if delivered now (`PreviewReceipt()`), what the pay is made of or what to aim for, fill bar with Tight and Perfect marks, grade chip, items and cells, the list of loaded items with current pay and rule notes, the Deliver button | `Cargo.Changed` (refreshed once per frame) |
| Hint line | `Packing` | "Drag furniture into the van · R or right-click to rotate" | phase |
| Item card (`ItemCardView` + `ItemDetailsView`) | `Packing`, while an item is hovered or held | icon, name, rarity, NEW badge, description, value, size and cells, every rule with its description, delivered count | `PackingStage.HoverChanged` |
| Toasts (`ToastView`) | any time | refusals ("Can't go there" + the reason), discoveries ("New in catalogue!") | `PackingStage.PlacementRefused`, `Collection.Discovered` |
| Receipt (`ReceiptView`) | `Summary` after a delivery | lines one by one (icon, name, notes, NEW, base value struck through, pay), items total, load bonus, total count-up with ticks, grade banner (confetti on Perfect), best delivery or "New best delivery!", then the upgrade card and Next house | `GameSession.LastReceipt` |
| Upgrade card (`UpgradeCardView`) | inside the receipt | next level name, size now and after, cells gained, price, Buy (`TryBuyUpgrade()`), or "Locked" with "Need N more coins", or "fully upgraded" | `CanBuyUpgrade` |
| Catalogue (`CatalogueView`) | HUD button, `C` or `Tab` (`Esc` closes) | every item in `GameSession.Catalogue`, common to epic: icon, name, rarity, value, size, rules, delivered count; items not delivered keep their info but the icon is a dark silhouette and says "Not delivered yet"; a header bar `found / total`; a detail panel for the selected item | opened on demand |

Phase routing (`GameUI.OnPhaseChanged`): the packing panel and hint show only in `Packing`; the item card hides outside it; the receipt opens in `Summary` only if a delivery happened in this visit (the first `Summary`, before any house, shows nothing); any other phase closes it.

## Key types and files

- `UI/GameUI.cs` — root: binding, phase routing, keys (Input System `Keyboard.current`), confetti, and an EventSystem with `InputSystemUIInputModule` if the scene has none.
- `UI/Core/UiAnimator.cs` — the UI's own animation clock, ticked by `GameUI.Tick(dt)` with unscaled time. Same `Ease` curves as `Feel/Tween`. A `key` replaces a running animation on the same target; a `tag` groups animations (the receipt sequence) so they can be stopped together. Editor tools tick it by hand to capture any moment.
- `UI/Core/Juice.cs` — pop, appear, fade, slide, shake. `CountUpLabel` counts numbers with ticks. `FillBar` stretches a rounded fill. `ConfettiBurst` pools UI confetti. `ViewPool<T>` reuses list rows.
- `UI/Core/UiTheme.cs` + `Art/UI/UiTheme.asset` — fonts, sprites and every colour (rarity: Common grey, Uncommon green, Rare blue, Epic purple; good, bad, tight, perfect). Views take colours from here, never from literals.
- `UI/Core/UiFormat.cs` — how coins, sizes (`2×1×1`), percents and rule notes are written.
- `Editor/UI/GameUiPrefabBuilder.cs` — builds the prefab in code and fails if any view reference is empty.
- `Editor/UI/UiAssetsBuilder.cs` — sprite import (9-slice borders), the two static TMP font assets, the theme.
- `Editor/UI/UiSandbox.cs` — builds `Scenes/Sandbox_UI.unity` and renders screenshots.

## Contracts and invariants

- **Views change the game only through `GameSession`:** `Depart()` (Deliver), `TryBuyUpgrade()` (Buy), `StartHouse()` (Next house). Deliver does nothing unless the phase is `Packing` and the van has items.
- **Rules are shown from data only:** chips use `ItemRule.DisplayName`, `Description`, `Icon`; notes use `RuleOutcome.Note` and `Mood`. A new rule needs no UI code.
- **Thresholds come from `GameConfig.Payout`** (Tight mark position and both bonus percents), never from literals.
- **Coins wait for the receipt:** `Depart()` pays at once, so on `Delivered` the HUD holds its old number and counts up when the receipt total lands (or when the next house starts).
- **NEW on the receipt uses `ReceiptLine.IsFirstDelivery`;** the collection is already updated by then.
- `Bind` can run again (editor tools rebind to a new session); button listeners and list pools are reused, not doubled.

## Tunables

| What | Default | Where |
| --- | --- | --- |
| Reference resolution, match | 1920×1080, 0.5 | `GameUI` prefab `CanvasScaler` |
| Receipt line interval | 0.32 s | `ReceiptView._lineInterval` |
| Toast lifetime, stagger, max visible | 2.4 s, 0.35 s, 4 | `ToastView` |
| Confetti pieces, duration | 70, 1.8 s | `ConfettiBurst` |
| Sounds (click, tick, pop, success, error) and volume | Kenney `click-a`, `tap-a`, `click-b`, `switch-a`, `switch-b`; 0.7 | `UiSounds` on the prefab root |
| Colours, fonts, sprites | see the asset | `Art/UI/UiTheme.asset` |

## Art and fonts

- Sprites are from the Kenney UI pack (CC0, licence in `Art/UI`), yellow theme. `ui_button_depth`, `ui_rounded`, `ui_circle` and `ui_bar` are white copies (made with ffmpeg) so one sprite can be tinted to any colour.
- Headings and numbers use **Kenney Future**. Descriptions use **Liberation Sans** (from TMP Essentials) for readability, as in the pack's own sample. Kenney Future has no `×` or `·`, so it falls back to the body font for them. Both font assets are static (baked atlas), so Play mode never rewrites them.

## How to rebuild and check

1. Menu **Azulon Task > UI > 1. Prepare assets**, then **2. Build GameUI prefab**, then **3. Build sandbox scene and capture screenshots**.
2. Batch mode: `-executeMethod AzulonTask.Editor.UI.UiBuildMenu.PrepareAssets`, then `-executeMethod AzulonTask.Editor.UI.UiBuildMenu.BuildAll`.
3. Screenshots land in `azulon-task-unity/Logs/Shots/ui_*.png` (git-ignored; Unity deletes `Temp/` on quit). The sandbox drives a session with a temporary config built in code (20 items with Kenney icons), finds a seed whose greedy packing fills the van, and captures: HUD while packing, item card, Perfect fill, receipt lines, count-up, finished receipt, upgrade bought, next upgrade, catalogue, an undelivered item, the next empty house, and a locked upgrade.

## Gotchas

- Batch mode has no Play mode: `Start`/`Update` do not run. The sandbox calls `GameUI.Bind` and `GameUI.Tick` itself and switches the canvas to Screen Space Camera so it renders into a RenderTexture.
- `EditorSceneManager.NewScene` unloads in-memory assets with no references, so the sandbox builds its config after creating the scene. The saved scene therefore has no config on its `GameContext`; it is a screenshot stage, not a playable scene.
- `AssetDatabase.ImportPackage` does not finish inside a `-quit` batch run, so TMP Essential Resources were extracted from the uGUI package directly (same files and GUIDs).
- The UI does not block world input while the catalogue is open; the packing view should ignore input when `GameUI.Catalogue.IsOpen` (or when the pointer is over UI).

## Related

- [Architecture](architecture.md)
- [Van packing](../concepts/van-packing.md)
