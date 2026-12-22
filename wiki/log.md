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

## [2026-12-21] update | Game.unity built by GameSceneBuilder from the real config, world, packing view and UI; headless GameSceneCapture playtest
- by: Claude Code (claude-opus-5-5)
- pages: systems/architecture.md

## [2026-12-21] update | Packing feel fixes from the Game.unity playtest: calm pile layout (no drop), interpolation only while dynamic (held item lag, items leaving the driving van), no freeze on hover (unloaded item hung in the air), pickable outline shader, ghost snaps, free-cell fill and landing-level band; PackingCaptureSteps drives the hand in the game playtest
- by: Claude Code (claude-opus-5-5)
- pages: systems/packing.md, reference/code-map.md
## [2026-12-21] update | UI simplified: slim HUD with an Upgrade button that shows only when affordable, compact packing panel, small item tooltip docked away from the van, short result card instead of the receipt and upgrade screens, discovery-only toasts; playtest checks the tooltip never covers the van and runs on in-memory progress
- by: Claude Code (claude-opus-5-5)
- pages: systems/ui.md, systems/architecture.md, reference/code-map.md
## [2026-12-21] update | World look: cargo box parts no longer overlap (posts, walls, lid, lining, stripes each own their space); warmer, softer lighting (sun 55/134, cooler ambient, lower albedos, post tuned, SSAO 0.7)
- by: Claude Code (claude-opus-5-5)
- pages: systems/world.md

## [2026-12-21] update | Merged the packing-feel, ui-focus and world-look fixes into main; confetti template hidden at start (no stray white square)
- by: Claude Code (claude-opus-5-5)
- pages: systems/packing.md, systems/ui.md, systems/world.md

## [2026-12-21] update | Packing round 2: hover picks the drawn model (ItemPicker, item FBX set readable), landing cell is the cell under the pointer (ray walked down through the box), held item floats at its landing level, grid only in Packing

## [2026-12-21] update | UI round 2: item tooltip follows the pointer and picks a spot off the hovered item, the van, the panel and other items (rule line only while held); HUD, packing panel, result and toasts restyled as soft white pills with no captions; playtest checks tooltip vs hovered item and van at matching shot aspect

## [2026-12-21] update | World round 2: rear tyres no longer cut into the cargo box (thin base + subframe between the wheels, capture checks wheels vs box at every upgrade size); golden, cosier light (lower warmer sun, warm bounce and haze, softer grading)

## [2026-12-21] update | WebBuild (WebGL for GitHub Pages) and GameVideoCapture (scripted gameplay video piped to ffmpeg); README written
- by: Claude Code (claude-opus-5-5)
- pages: systems/architecture.md

## [2026-12-22] update | Web build with PC look and small download, offline 60 fps video recorder, landing picture renderer
- by: Claude Code (claude-opus-5-6)
- pages: systems/architecture.md

## [2026-12-22] update | Fixed tooltip rarity and coin overlap, cut-off rule line and banner stars over text
- by: Claude Code (claude-opus-5-6)
- pages: systems/ui.md

## [2026-12-22] update | Refusal label is a clean red pill at a constant screen size; ui_bar sprite redrawn as an even bar
- by: Claude Code (claude-opus-5-6)
- pages: systems/packing.md,wiki/systems/ui.md

## [2026-12-22] update | Scene renamed from Game.unity to Gameplay.unity; GameSceneBuilder, README and pages follow the new name
- by: claude (claude-opus-5-6)
- pages: systems/architecture.md,systems/ui.md

## [2026-12-22] update | Scripts split into Models, Controllers and Views; GameSession, CargoGrid, Wallet, CollectionLog, DeliveryDirector, PackingHand and GameUI renamed to GameModel, CargoModel, WalletModel, CollectionModel, DeliveryController, PackingController and GameUiController; all code comments removed
- by: claude (claude-opus-5-6)
- pages: systems/architecture.md,systems/packing.md,systems/ui.md,systems/world.md,concepts/van-packing.md,workflows/add-an-item.md

## [2026-12-22] update | Model, View and Controller suffixes added to 34 more classes, for example ItemDefinition to ItemModel, CargoBay to CargoBayView, GameContext to GameController; naming rule written down
- by: claude (claude-opus-5-6)
- pages: systems/architecture.md,systems/packing.md,systems/ui.md,systems/world.md,concepts/van-packing.md,workflows/add-an-item.md
