---
title: Van packing (core concept)
type: concept
summary: "The game of the Azulon test task: a delivery van drives through a small city; at each house the player packs a pile of 3D furniture into the van's 3D cargo grid, gets paid per item and upgrades the van."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Models
updated: 2026-12-21
status: current
tags: [concept, inventory, gamification]
---

# Van packing (core concept)

## Player-facing rule

The player drives a small delivery van through a low-poly city. The van's cargo space is the **inventory**: a 3D grid of cells.

One trip (about 1–2 minutes):

1. **Arrive.** The van drives up to a house and parks. A pile of furniture lies outside, tumbled about by physics.
2. **Open.** The van roof swings open and the camera moves above the van. The cargo grid lights up.
3. **Pack.** The player grabs an item from the pile, moves it over the van and drops it. The item falls like in a real van: it lands on the floor or on top of other items. Right-click or `R` turns it 90°. A ghost shows where it will land: green if allowed, red with a reason if not ("Too heavy to stack"). Items can be taken back out and thrown on the pile (only when nothing rests on top of them).
4. **Deliver.** The player presses Deliver. The roof closes, the van drives off, and a receipt counts up the pay item by item, with rule effects and the load bonus.
5. **Upgrade.** Between houses the player can buy a bigger cargo space. Then the van goes to the next house; later houses have rarer, pricier items.

The pile always holds more than the van (about 1.5 times its volume), so every house is a choice: what is worth the space?

| Task requirement | In this game |
| --- | --- |
| Collection (all items, with name, icon, description, attributes) | **Catalogue** screen: every item with icon, name, description, size, value, rarity and rules. Delivered items show a count; new ones are marked. |
| Acquire through a simple interaction | Drag an item from the pile into the van. |
| Inventory (owned items) | The van's cargo grid, plus a side list of what is loaded and what it pays. |
| Meaningful mechanic | Spatial 3D packing with item rules, paid per trip; van upgrades and catalogue discoveries as progression. |

## Item rules (behaviours)

Each item can carry rules. A rule can refuse a placement, change the item's pay, or both. Starter set:

| Rule | Effect |
| --- | --- |
| Heavy | Must stand on the van floor. |
| Fragile | Pays +25% if nothing rests on it; pays 0 ("Crushed!") if something does. |
| Set bonus | Pays more when every item of its set travels in the same van (for example living room: sofa, coffee table, TV). |

## Rewards and feedback

- **Live pay preview:** the HUD shows the van's current pay, fill percent and load grade while packing.
- **Load grade:** at 80% fill the load is *Tight* (+15%); at 100% it is *Perfect* (+50%) with a celebration.
- **Discovery:** the first delivery of an item adds it to the catalogue and pays +50% for that one copy ("New!").
- **Upgrades:** a longer box, a high roof, then a moving truck. The grid grows on screen.
- **Best delivery** and houses delivered are tracked.

## Numbers

Defaults live in the data assets; the "Where" column names the source.

| What | Default | Where |
| --- | --- | --- |
| Cell size in the world | 0.5 units | `CargoBayView.DefaultCellSize` |
| Van levels (cells x·y·z, price) | 3·2·4 free; 3·2·5 for 250; 3·3·5 for 700; 4·3·6 for 1600 | `VanUpgradeTrack` asset (`VanUpgradeModel`) |
| Pile volume | 1.5 × van volume, at most 48 items (about 18 for the starter van) | `PileSettings` asset |
| Pile rarity weights (per item) | Common 30, Uncommon 20, Rare 14, Epic 6; +2 × rarity per house | `PileSettings` asset |
| Items | 35, from 1 to 8 cells; values in [Add an item](../workflows/add-an-item.md#starter-content) | `Content/Items/` |
| Tight / Perfect load bonus | 80% fill → +15%; 100% → +50% | `PayoutSettings` asset |
| First-delivery bonus | +50% for the first copy | `PayoutSettings` asset |

## How it is implemented

See [Architecture](../systems/architecture.md). Game rules are plain C# in `AzulonTask.Models` (no scene objects). The world, packing and UI are views in `AzulonTask.Presentation`; they call `GameModel` and listen to its events.

## Design intent

- The inventory is the game: the mechanic comes from the inventory, it is not bolted on.
- Items and behaviours are data: a new item is one asset; a new behaviour is one `ItemRule` subclass plus an asset.
- Small scope, high polish: one street, one van, one interaction done well.
- Visual style is our own low-poly city (Kenney CC0 kits). Only the grid-packing genre is borrowed, not any specific game's look.

## Open questions

- Should leftover pile items cost anything? Now they are simply left behind.
- Height: the grid is fully 3D (stacking). If stacking proves fiddly, van levels can set height 1 with no code change.

## Related

- [Overview](../overview.md)
- [Architecture](../systems/architecture.md)
- [Add an item or a behaviour](../workflows/add-an-item.md)
