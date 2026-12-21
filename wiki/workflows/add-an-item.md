---
title: Add an item or a behaviour
type: workflow
summary: "How to add a new item (model, asset, prefab, icon) or a new item behaviour (one ItemRule subclass plus an asset) with no game code changes, and how the content tools work."
sources:
  - azulon-task-unity/Assets/AzulonTask/Scripts/Editor/Content
  - azulon-task-unity/Assets/AzulonTask/Content
  - azulon-task-unity/Assets/AzulonTask/Prefabs/Items
  - azulon-task-unity/Assets/AzulonTask/Tests/Content
updated: 2026-12-21
status: current
tags: [content, items, workflow, editor-tools]
---

# Add an item or a behaviour

## Purpose

Items and behaviours are data. Adding one needs no change to the game code. This page is the recipe, and it doubles as the script for the submission video. The design is in [Van packing](../concepts/van-packing.md); the prefab contract is in [Architecture](../systems/architecture.md#contracts-and-invariants).

## Add a new item

1. **Drop the model** (FBX) anywhere under `Assets/AzulonTask/Art/`. If it has an icon, put a PNG with the same file name under `Art/Kenney/Icons/` (any subfolder). Icons there import as sprites on their own.
2. **Select the model** in the Project window and run **Azulon Task > Content > Create Item From Selected Model**. The tool:
   - measures the model and works out its size in cells,
   - creates `Content/Items/<model name>.asset` with that size and the matching icon,
   - bakes `Prefabs/Items/<id>.prefab` and links it,
   - adds the item to the `ItemCatalogue`.
3. **Fill in the asset** in the Inspector: display name, description, rarity, value, rules (drag `Content/Rules/Heavy` or `Fragile` into the list).
4. **Press Play.** The item can now show up in piles. It appears in the catalogue screen too.

Change the size later? Edit **Size** on the item, then run **Azulon Task > Content > Rebake All Item Prefabs**. If the model is bigger than the new size, the baker shrinks it to fit.

Delete an item? Delete its asset. The catalogue updates itself.

## Add a new behaviour

1. Write one class in `Scripts/Runtime/Core/Items/Rules/`:

   ```csharp
   [CreateAssetMenu(menuName = "Azulon Task/Rules/Back Wall", fileName = "BackWallRule")]
   public sealed class BackWallRule : ItemRule
   {
       public override PlacementCheck CheckPlacement(in PlacementQuery query) =>
           query.Origin.z == 0 ? PlacementCheck.Allowed : PlacementCheck.Refuse("Strap it to the back wall");
   }
   ```

   Override `CheckPlacement` to refuse a spot, `Evaluate` to change the pay, or both.
2. **Create the asset:** Create > Azulon Task > Rules > Back Wall, in `Content/Rules/`. Fill in its display name and description (the UI shows them).
3. **Add the rule** to the items that need it, in their Rules list.

Nothing else changes: the cargo grid asks every rule of an item before a placement, and the payout asks every rule at delivery.

## How the content tools work

All tools are in `Scripts/Editor/Content/` and under the menu **Azulon Task > Content**.

| Menu | What it does |
| --- | --- |
| Create Item From Selected Model | New item asset, prefab and icon from a model (see above). |
| Rebake All Item Prefabs | Rebuilds every item prefab from `ItemBakeSettings`. Prefab GUIDs stay the same. |
| Collect Items Into Catalogue | Puts every `ItemDefinition` under `Assets/AzulonTask/Content` into `Content/Settings/ItemCatalogue`. Sandbox stand-in items in other folders stay out. Also runs on its own when item assets change. |
| Reimport Item Icons As Sprites | Makes every PNG under `Art/Kenney/Icons` a sprite. |
| Create Missing Starter Content | Creates the starter items, rules, sets and config assets. Skips any that exist, so it never overwrites your edits. |
| Log Balance Report | Logs every item's cells and value per cell, and what the pile generator makes for each van level. |
| Render Item Lineup | Renders all items on a cell grid next to the van, and a fully packed starter van, to `azulon-task-unity/Logs/Shots/` (git-ignored). |
| Build All Content | All of the above in order. Batch mode: `-executeMethod AzulonTask.Editor.Content.ContentBatch.BuildAll`. |

**Prefab baking.** `ItemBakeSettings` (`Content/Settings/`) holds one recipe per item: the model, an extra scale and a yaw. A prefab is built like this:

- The root sits at the bottom-left-back corner of the footprint. It has a `BoxCollider` the size of the footprint, 0.02 units smaller on each side, and no Rigidbody.
- The model is a child named `Model`, scaled by its kit scale times the recipe's extra scale, and turned by the recipe's yaw so its front faces −Z like the furniture (the arcade cabinet, pinball and vending machine are turned 180°).
- The model is placed by its measured bounds, not by its pivot: Kenney pivots sit at corners in the Furniture kit and at the centre in the mini kits. It is centred in the footprint and stands on y = 0.
- If the model is bigger than the item's size, it is shrunk evenly to fit.
- Size in cells = ceil(model size / 0.5), with a 4% tolerance so a model exactly one cell wide does not take two.

**Kit scales.** The Kenney kits use different units. The Furniture kit is about 10 times bigger than the car kit, so it is drawn at 0.1. The Shop and Arcade mini kits match the car kit, so they stay at 1.0. At these scales the fridges (the tallest furniture) are just under 1 unit, the height of the starter van's cargo (2 cells).

**Starter content.** `StarterContentSeed.cs` made the 35 starter items, the rules and the config assets once. After that, the assets are the truth: edit them in the Inspector. The seed only fills gaps.

## Starter content

35 items from the Kenney Furniture, Shop and Arcade kits. Sizes run from 1 cell (radio, teddy, plant) to 6 (bathtub, double bed) and 8 (claw machine). Every item fits the starter van (3×2×4) if you turn it.

| Rarity | Items | Value per cell |
| --- | --- | --- |
| Common | 14 (chairs, tables, box, cart, single bed, bookcase…) | 8–15 |
| Uncommon | 13 (sofas, fridge, washer, TVs, lamp, bathtub, double bed…) | 15–26 |
| Rare | 5 (teddy, flat TV, vending machine, gacha, double fridge) | 40–60, mostly small |
| Epic | 3 (arcade cabinet, pinball, claw machine) | 47–60, 4–8 cells |

Rules (`Content/Rules/`):

| Rule | Items |
| --- | --- |
| Heavy | bookcase, toilet, washer, fridge, bathtub, vending machine, double fridge, arcade, pinball, claw machine |
| Fragile | potted plant, microwave, vintage TV, computer screen, flower display, floor lamp, flat TV |
| Living room set (+50%) | sofa, coffee table, flat TV |
| Kitchen set (+40%) | fridge, microwave |
| Game corner set (+50%) | arcade cabinet, pinball |

The full table with every value: run **Log Balance Report**.

## Checks

`Tests/Content/` (assembly `AzulonTask.Tests.Content`) checks the real assets: every item has a name, description, icon, prefab and value; ids are unique; every item fits the starter van; the catalogue holds every item; each prefab root has a footprint-sized box collider and no Rigidbody; each model sits inside its footprint on the floor; rules have names; set members carry their set rule; the pile is bigger than the van at every van level.

## Gotchas

- Unity wipes `Temp/` when it quits, so the lineup PNGs go to `Logs/Shots/`. Pass `-shotsDir <path>` to change it.
- The first render after building a scene comes out flat (no lighting yet). The lineup renderer throws one frame away first.
- `PileSettings.MaxItems` is 48. The generator stops at 1.5 vans of cells first, so a starter pile has about 18 items, a high-roof pile about 34 and a moving-truck pile about 48 (1.33 vans). The pile view must handle that many bodies.
- Full sets are rare in early piles: at the first house a full living room set is in about 8% of piles, the kitchen 12%, the game corner 2% (balance report, 300 piles). Later houses and bigger vans raise this to 20–55%.
- The `delivery-flat` bed is at y = 0.5 and runs from the back (z = −1.65) to the cab (z ≈ 0.45). Without its mirrors the body is a little narrower than 1.5, so a full 3-cell-wide load sticks out slightly at the sides.

## Related

- [Van packing](../concepts/van-packing.md)
- [Architecture](../systems/architecture.md)
