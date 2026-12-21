# Wiki log

Append-only, newest at the bottom. Format: `## [YYYY-MM-DD] <op> | <title>` plus `- by:`, `- pages:`, `- sources:`, `- note:` bullets ([SCHEMA.md](SCHEMA.md#indexmd-and-logmd)). Append with `python wiki/_tools/wiki.py log ...`.

## [2026-12-21] bootstrap | Wiki scaffolded from the Ignorant Games vault template
- by: scripts/skills.py scaffold
- pages: SCHEMA.md, overview.md

## [2026-12-21] update | Van packing concept (3D) and architecture page with scene contracts
- by: Claude Code (claude-opus-5-5)
- pages: concepts/van-packing.md, systems/architecture.md

## [2026-12-21] update | Starter content: 35 items, Heavy/Fragile/3 set rules, config assets, prefab baker and lineup render; new add-an-item workflow; Numbers table: upgrade prices 250/700/1600, pile max 18 items, per-item rarity weights
- by: Claude Code (claude-opus-5-5)
- pages: workflows/add-an-item.md, concepts/van-packing.md

## [2026-12-21] update | Pile cap 48 so every van level overflows; Arcade kit machines turned to face -Z; balance report logs full-set odds
- by: Claude Code (claude-opus-5-5)
- pages: workflows/add-an-item.md, concepts/van-packing.md

## [2026-12-21] update | Add the packing view page: pile physics, grab and drag, landing ghost, drop effects, grid, delivery, sandbox
- by: Claude Code (claude-opus-5-5)
- pages: systems/packing.md

## [2026-12-21] update | Packing page: grid follows the bay, label safe without TMP, smoke checks for move, unload and delivery
- by: Claude Code (claude-opus-5-5)
- pages: systems/packing.md

## [2026-12-21] concept | UI system page: HUD, packing panel, receipt, catalogue
- by: Claude Code (claude-opus-5-5)
- pages: systems/ui.md
- sources: azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Presentation/UI, azulon-task-unity/Assets/AzulonTask/Scripts/Editor/UI
- note: New page for the GameUI prefab, its views, contracts, tunables and the screenshot sandbox.

## [2026-12-21] update | World view: street, van, director, camera rig, look
- by: Claude Code (claude-opus-5-5)
- pages: systems/world.md

## [2026-12-21] update | World view: tailgate folds down for packing, upgrade grow cannot get stuck
- by: Claude Code (claude-opus-5-5)
- pages: systems/world.md

## [2026-12-21] update | Merged the content, packing, UI and world branches into main; world tailgate fold-down and grow fix included
- by: Claude Code (claude-opus-5-5)
- pages: systems/world.md, systems/packing.md, systems/ui.md, workflows/add-an-item.md

## [2026-12-21] update | Catalogue collector and content tests only look under Content, so sandbox stand-in items stay out of the real catalogue
- by: Claude Code (claude-opus-5-5)
- pages: workflows/add-an-item.md

## [2026-12-21] update | UI: HUD coins now wait for the receipt (held before Depart); upgrade Buy button is blocked until the card refreshes
- by: Claude Code (claude-opus-5-5)
- pages: systems/ui.md
