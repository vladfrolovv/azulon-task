---
name: figma-layout
description: Use when turning a Figma layout export (FigML XML, nodes prefixed ICN_, BTN_, TXT_, IGNORE_) into a Unity UI Toolkit UXML/USS screen in an Ignorant Games game, restyling an existing screen or popup to a new design, wiring ICN_ sprites, or repairing a UXML that UI Builder filled with inline styles (screens that no longer open, values that look right in Builder but not in game).
---

# Figma layout to UI Toolkit

Translate a designer's Figma frame into the screen's UXML / USS without breaking a single binding, state or animation of the screen it replaces. The design changes how a screen looks, never what it does.

Per-game values: `games/<game>.md` → **Art pipeline** (layout files and their view class, export folders, panel scale, font, button conventions, 9-slice reference). Read first: the game's menu / UI framework wiki pages (listed there), [UI Builder rules](references/ui-builder.md), and the `unity:ui-uitk` skill's USS restrictions if USS is unfamiliar. Scripts in `scripts/` run in Windows PowerShell 5.1 or PowerShell 7.

## Inputs

- `<UI>/XML/<Screen>.xml` (FigML export) plus `<Screen>.png` (rendered frame). Look at the PNG: it settles every ambiguity in the XML.
- `<UI>/Sprites/<Screen>/ICN_*.png`, exported at 1x, one per `ICN_` node; shared ones in the common folders.
- The current UXML, USS and the view class that queries its elements.

The export comes from [figma-screen-prep](../figma-screen-prep/SKILL.md); the end-to-end card flow is [ui-card-flow](../ui-card-flow/SKILL.md).

## Naming rules (from the designer)

| Node | Becomes |
| --- | --- |
| `ICN_<Name>` | A sprite: `background-image` on the matching element, from `<UI>/Sprites/**/ICN_<Name>.png`. Children are baked into the sprite: skip them. |
| `BTN_<Name>` | The existing `ui:Button` for that action, keeping its `name`, classes and click logic. Never a new button. |
| `TXT_<Name>` | A `ui:Label` (or the button's text) keeping the existing `name` and binding; `characters` is sample text unless it is static copy. |
| `IGNORE_*` | Skip (background, 3D hero placeholder, underlay screenshot). |
| No prefix, inside an `ICN_` | Skip (`Ellipse_*`, `Vector_*`, image rectangles): baked. |
| `PANEL_`, `ROW_`, `CARD_`, `TABS_`, `GRID_`, `BAR_`, `POPUP_`, `INPUT_`, `Wallet`, `Group_*` | Layout containers only: map to the existing container, no sprite of their own. |

## Procedure

1. **Dump the design.** `powershell -File scripts/figma-layout.ps1 -Xml <xml> -Sprites <UI>/Sprites -Scale <panel scale>`. It prints every node with absolute frame position, size, constraints, fill, stroke, shadow and text, the same in panel pixels, then one line per `ICN_` name with sprite size, import type and the ready-to-paste USS `url(...)`. `MISSING` lines are icons without a sprite.
2. **Map nodes to existing elements.** List the screen's elements in the UXML and the names the view queries. Every `BTN_`/`TXT_` lands on an existing element; anything the design adds that the game cannot drive (sample prices, extra tabs) is styling only or a question for the user.
3. **Compute geometry** (below), then write UXML structure and USS rules. Prefer flex rows and columns with margins measured from the design; `position: absolute` only for overlays (ticks, badges, art on cards, labels on a sprite).
4. **Style state with classes and sprite swaps,** never with inline styles or new C# styling. Use the state classes the view already toggles (grep `AddToClassList`, `EnableInClassList`, `SetEnabled`).
5. **Elements built in code** (cells, packs, pips, flyers) are styled through their classes in the USS. Touch C# only to add a styling hook class (for example `item__swatch--<slot>-<index>` for per-item sprites); keep logic untouched.
6. **Missing icons:** finish with a fallback (code-drawn shape, a reused sprite) and list each with the fallback used, asking what to use or to import it. Do not invent art.
7. **Validate:** `powershell -File scripts/check-uxml.ps1 -Uxml <uxml> -Uss <uss> -View <view.cs> -Assets <game assets root>` must print `PASS` (UXML parses, no inline styles, every queried name exists, braces balance, `-unity-slice-scale` has `px`, every USS guid resolves). Then ask the user to focus the Editor and read `%LOCALAPPDATA%/Unity/Editor/Editor.log` for `<file>.uss (line N): warning` and exceptions, and to check Play mode: every screen opens, back returns, states switch.
8. **Wiki:** update the visual-style and touched screen paragraphs on the game's menu page, add new gotchas, bump `updated:`, append `wiki/log.md` ([wiki-sync](../wiki-sync/SKILL.md)).
9. **Report** in at most 5 lines plus questions: what changed per screen, code hooks added, deviations from the design's constraints and why, missing icons with fallbacks.

## Geometry

- **Scale.** Design px × panel scale = USS px, rounded to whole pixels. The scale comes from `PanelSettings` (scale-with-screen, reference resolution, match) applied to the frame size; PoP: 2560x1180 frame, reference 1920x1080, match 0.6 → 2164x997 panel → 0.85.
- **Coordinates.** Children of a `Frame` are relative to the frame; children of a `Group` are in the parent frame's space. The dump resolves both to absolute.
- **Sprite boxes.** A `Rectangle` with an image fill shows the image at the rectangle's size: use it. A `Vector` or `Group` with an outside stroke or shadows was exported with them: use sprite px / 2 × scale and shift the origin by the stroke (PoP grey buttons: 6 px, so the element box is `(w + 12) x (h + 22)` design px). Rotated groups export their rotated bounding box.
- **Slanted art** (cards, swatches, tabs): visual centres sit off the box centre; reproduce the design's offsets with `translate` or absolute `left` / `top` on the children, and let neighbouring slanted cards overlap with negative margins.
- **Constraints.** `MIN` → `left` / `top`, `MAX` → `right` / `bottom`, `CENTER` → centring, `SCALE` → stretching both edges. Designers often leave right-side panels on `MIN`; on a 16:9 panel they overflow, so anchor them right and say so in the report.
- **Calibration.** Keep one top offset for top-anchored elements across screens (PoP: 20 px above `0.85 × design y`, matching the lobby coin pill).
- **Short screens.** Check every column against the panel height at both aspects: fixed blocks (PoP: 680 px shop cards) need a container at least that tall.

## Sprites and USS

- Sprite URL: `url("project://database/Assets/.../ICN_X.png?fileID=21300000&guid=<meta guid>&type=3#ICN_X")`. A texture imported as Default (not Sprite) uses `fileID=2800000`; it works either way, but mention the import type to the user.
- **9-slice** reusable buttons instead of exporting per size: `-unity-slice-left/right/top/bottom` from the reference button on the game page, plus `-unity-slice-scale: <scale>px;` (the unit is required; a bare number is ignored with a warning).
- Fixed-size sprites: `-unity-background-scale-mode: stretch-to-fill` for backgrounds sized to the sprite, `scale-to-fit` for icons.
- `background-color: rgba(0, 0, 0, 0)` and `border-width: 0` on every sprite button, or the theme and common styles paint them.

## Buttons (house `ChunkyButton` convention)

- `ChunkyButton.DressAll` adds a `.btn__face` (with `.btn__gloss`) to every `.btn` and moves button text into a `.btn__label` child. On sprite buttons hide the face: `.x .btn__face { display: none; }`. The press stays (`scale` and `translate` from `.app .btn:active`). Pulse and shine helpers stay on the primary call to action.
- Every button rule is the five-state group `.app .x, .app .x:hover, .app .x:active, .app .x:focus, .app .x:hover:active` (add `:disabled` when it must keep the image). State variants repeat the group. Put per-element `margin` in a separate single `.app .x` rule, outside the group, or hover resets it.
- Button text is styled in `.x .btn__label`, not on the button. UI Builder never shows that child, so check text in Play mode.
- Disabled states need a visual: `-unity-background-image-tint-color` on the button, lowered `opacity` on its label and icon.

## Text

- One font for the whole screen root (game page). Do not set fonts per element.
- Figma stroke 4 / shadow 6: `-unity-text-outline-width: 3px; -unity-text-outline-color: #000000; text-shadow: 0 5px 0 #000000;`. Stroke 3 / shadow 3 to 4: `2px` and `0 3px 0`. Font size × scale. Synthetic bold widens glyphs: `letter-spacing` -6 px for large text, -8 px for 40 to 60 px, -3 to -4 px for small. Copy colours exactly.

## States and animations

- **Inventory states first.** Before writing USS, list every state the view drives (locked, selected, claimed, ready, disabled, empty, error). Each needs a sprite or a visual in the export; a missing one is a question for the card (or a named fallback).
- **Code toggles classes, USS animates.** Entrances and state changes are `transition-property` / `transition-duration` / `transition-timing-function` on `opacity`, `scale`, `translate`, `rotate`, `-unity-background-image-tint-color`; keep them short (0.12 to 0.3 s, `ease-out-back` for pops, `ease-out` for fades). Staggered lists add a per-item `transition-delay` class or a short delay in the view.
- **Looping or sequenced motion** (pulse, shine, count-up, fill bars, card flips) goes in the view with DOTween or existing helpers, writing `style.scale` / `style.translate` on a wrapper element, never on a `.btn` itself (inline scale cancels the press).
- Keep every existing animation working: changing the look never removes behaviour.

## Inline styles from UI Builder

UI Builder writes `style="..."` whenever a value is set on the element itself, including the Display and Opacity toggles people use to preview screens. Inline wins over every selector, so a stored `display` or `opacity` locks a screen and other values silently override the stylesheet.

To repair: list them (`check-uxml.ps1`), move every intentional value into the selector that owns the element (button text into `.x .btn__label`; for a fixed block keep its container tall enough), drop preview-only `display` / `opacity` / `is-shown` leftovers, then strip them with `sed -i -E 's/ style="[^"]*"//g' <uxml>`. Builder sometimes corrupts lengths (`0 5528249px 0` for 5.528249 px): restore the decimal. Flag values that look accidental (a 15 px shadow among 3 to 5 px ones) instead of copying or dropping them silently. How to edit without creating them: [references/ui-builder.md](references/ui-builder.md).

## Gotchas

- Never rename an element the view queries; `Q<T>` returns null and throws at first use.
- Do not hand-write `style="..."`, `z-index`, `gap`, `box-shadow`, gradients or `:nth-child` (see `unity:ui-uitk`).
- PoP: `.screen` is visible by default; `screen--live`, added at Start, makes it transparent until `is-shown`. Non-lobby screens carry `is-hidden` in the UXML only so UI Builder shows the lobby.
- Shared overlays (currency pill, toast, flyers layer) sit outside the screens: restyling them affects every screen.
- A font asset without a fallback table does not render non-Latin text (nicknames).
- `python` may be the Windows Store stub; the wiki tools then need a real Python.
