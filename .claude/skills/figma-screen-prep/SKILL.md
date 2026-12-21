---
name: figma-screen-prep
description: Use when preparing an Ignorant Games screen in Figma for Unity - importing Codex extractions into the raw-assets section, polishing raw sprites into clean vectors or clean rasters, assembling a dev-ready frame from a concept, renaming and restructuring its layers to the ICN_/BTN_/TXT_/IGNORE_ standard, or exporting the frame as FigML XML plus 1x ICN_ sprites into the Unity project.
---

# Figma screen prep (raw assets → dev-ready frame → export)

The middle of the pipeline: [codex-delegate](../codex-delegate/SKILL.md) produced a concept and raw sprites; this skill turns them into a clean, correctly named dev-ready frame and exports it; [figma-layout](../figma-layout/SKILL.md) turns the export into UXML/USS. Load `figma:figma-use` before any `use_figma` call (and `figma:figma-generate-design` before visible changes).

File key, page id, section ids, frame size, export folders and sprite templates: `games/<game>.md` → **Art pipeline**. Scripts are in `scripts/` next to this file (`~/.claude/skills/figma-screen-prep/scripts/` when linked, `.claude/skills/figma-screen-prep/scripts/` in a repo copy).

## 1. Import raw assets

`upload_assets` (`currentPageId` = the art page, one URL per PNG, POST the bytes with `curl -X POST -H "Content-Type: image/png" --data-binary @file <url>`), then one `use_figma` call that creates a frame `<Screen>` inside the raw-assets section, moves the uploaded nodes into it in a grid and names each node exactly after its file (`ICN_*`).

## 2. Polish

Goal: every sprite looks clean at 1x and 2x. Per asset pick the cheapest clean option:

| Asset | Make it |
| --- | --- |
| Flat shapes: panels, pills, buttons, bars, strips, simple icons (arrow, check, lock, plus) | **Vector.** Rebuild with Figma shapes / pen paths: fill, black outline as an outside stroke, the hard drop shadow as a `DROP_SHADOW` with 0 blur, highlight as a second shape. Match the concept's colours with eyedropper values from the PNG. |
| 9-sliced panels and buttons | Vector with straight even borders and no content, so the slice corners hold (the game page names the reference button). |
| Illustrations: chests, coin piles, characters, rich items | **Raster** from the Codex upscale, cleaned: transparent background, no halos (trim the matte), no cropped edges. Downscale to 2x the size it shows at in the frame. |
| Anything already in dev-ready with the same look | **Reuse** the existing node (copy it); never duplicate the art under a new name. Check the loose `ICN_*` nodes in dev-ready and the exported sprites folder first. |

Never leave AI noise (wobbly outlines, smeared text, jpeg fringes) in a vector-able shape: redraw it. Text is never baked into a sprite unless it is a logo.

## 3. Assemble

Duplicate the closest dev-ready frame (same header, back button, wallet, backdrop) so shared parts stay identical, rename it to the screen, and rebuild the body from the concept on top: frame size from the game page, real `TEXT` nodes in the game font with the house stroke/shadow, the polished sprites at their concept positions. Put the frame in dev-ready in the free space right of the others and place one copy of every new sprite loose next to it (the exporter takes sprites from there). Screenshot the frame next to the concept and fix obvious differences once.

## 4. Hierarchy standard

The frame must read like the existing dev-ready reference frames; `figma-layout` relies on it.

| Prefix | Use for | Rules |
| --- | --- | --- |
| `<Screen>` | the root `FRAME`, `clipsContent` | Name = the screen's id in Unity (`MainMenu`, `Upgrades`, `Popup_Settings`). |
| `IGNORE_<What>` | backdrop, 3D hero placeholder, underlay screenshots, guides | Top-level, first children. Never exported. |
| `ICN_<Name>` | every sprite (a group, vector or image rectangle that becomes one PNG) | PascalCase after the prefix, unique per look (`ICN_BTN_Gray`, `ICN_Tab_BG_Selected`). Same art = same name everywhere. Children of an `ICN_` are baked and may keep raw names. State variants are siblings with a suffix: `_Active` / `_Unactive`, `_Selected`, `_Full` / `_Empty`, `_Locked`. |
| `BTN_<Action>` | anything tappable | A `FRAME` holding its `ICN_` background, icon and `TXT_`. One per button the game already has; the action matches the Unity element (`BTN_Back`, `BTN_Buy_Tank`). |
| `TXT_<Role>` | every text node | Sample copy is fine; the name says what the game writes there (`TXT_Price`, `TXT_Title`). |
| `PANEL_`, `ROW_`, `CARD_`, `TABS_`, `GRID_`, `BAR_`, `POPUP_`, `INPUT_` | layout containers | `FRAME` (preferred) or `GROUP`; no sprite of their own: a background is an `ICN_` child. Repeated items share one name (`CARD_Level` x N) and code builds them. |
| `Wallet` | the shared currency pill | Keep as is. |

Checks before export (one read-only `use_figma`): no default names (`Group 12`, `Rectangle 4`, `Frame 3`) outside `ICN_`/`IGNORE_` subtrees; no hidden layers outside `IGNORE_`; every `ICN_` name has a loose copy in dev-ready; every `BTN_` and `TXT_` maps to an element the screen's view queries. List the ones that do not and decide: rename, mark `IGNORE_`, or ask the user.

## 5. Export

1. **XML.** No computer-use by default. Ask the user to export it (one minute): Figma desktop, select the frame, `Ctrl+K`, type `figml`, run **FigML - Figma XML Exporter Plugin**, save to `<UI>/XML/<Screen>.xml`; meanwhile wait for the file in the background (`until [ -f <path> ]`), not with screenshots. A screen prepared in HTML instead of Figma exports the same XML with `html-screen` `screen.py xml` ([spec](../../specs/2026-10-23-html-screen-skill.md)). Driving Figma with computer-use only when the user asks. Never hand-write the XML.
2. **Reference PNG.** `get_screenshot` of the frame at `maxDimension` 2560 → `<UI>/XML/<Screen>.png`.
3. **Sprites.** For every distinct `ICN_`, export its loose dev-ready copy at 1x to `<UI>/Sprites/<Screen>/ICN_<Name>.png`. **The MCP `download_assets` PNG is flattened onto the canvas and section colour (opaque `#242424` corners), so never use it for sprites.** Use `download_assets` with `defaultFormat: "svg"`, delete the `<rect ... fill="#1E1E1E"/>` and the `<path d="M-...` section-background lines, and rasterise with headless Chrome on a transparent page: `bash scripts/svg2png.sh <svg-dir> <png-dir>` does a whole folder. Vectors you built from known parameters can be generated as SVG by a small script instead (cheaper than pulling SVG strings through `use_figma`, which floods the context). Image-fill sprites (`rawImages`) download as they are. Check the corner pixel has alpha 0 before importing (shared sprites go to `Common/`; an existing file with the same art is reused). Sprites over 2048 px on a side: export smaller or 9-slice.
4. **Import settings.** `powershell -File scripts/import-sprites.ps1 -Screen <Screen> -Sprites <UI>/Sprites -MetaTemplate <meta> -AtlasTemplate <atlas>` (templates from the game page) writes a Sprite `.meta` with a fresh guid for every PNG without one, the folder meta and the `Atlases/UI_<Screen>` sprite atlas, and reports duplicate guids (must be 0). Downscale large AI illustrations first (about 256 px on the long side is plenty for 1x UI). Never commit a `.meta` with a duplicated guid.
5. Run `powershell -File ../figma-layout/scripts/figma-layout.ps1 -Xml <xml> -Sprites <UI>/Sprites`: no `MISSING` lines means the export is complete.

Then continue with `figma-layout`.
