---
name: menu-backdrop-shader
description: Use when building or changing the patterned 2D background behind a menu hero or a results screen (win, lose) in an Ignorant Games Unity game - the backdrop shader, its tiled pattern, the centre glow, per-screen colours - or when a Trello flow step says "2D Patterned Background shader" or "Update background shader".
---

# Patterned backdrop shader

A menu without ground: a camera-child quad draws the background behind the 3D hero. Concepts use one look everywhere: a flat base colour, a soft radial glow behind the hero, and a tiled doodle pattern laid over in **overlay** blend at low opacity, slightly rotated (PoP's Figma `IGNORE_BG` group: `PANEL_GradientBG` + `ICN_Pattern`, opacity about 0.21, rotation about -10°). Shader, materials and wiring of the game: `games/<game>.md` → **Art pipeline** (row Backdrop).

## Build it as one shader

- Material properties, set from a config, not hard-coded: `_BaseColor`, `_GlowTex` (a blurred dot exported from Figma, R8 or alpha), `_GlowColor`, `_GlowCenter`, `_GlowScale`, `_PatternTex` (tileable, wrap Repeat), `_PatternTiling`, `_PatternRotation`, `_PatternOpacity`, `_PatternScroll` (slow drift, optional).
- Order: base → glow composited in overlay mode over the base → pattern in overlay mode over that. Overlay: `a < 0.5 ? 2ab : 1 - 2(1-a)(1-b)` per channel, lerped by opacity. Screen-space or quad UVs corrected by aspect so the pattern stays square at every aspect.
- URP unlit, opaque, one pass, no depth write; two texture reads, cheap enough for low-end Android.
- Per-screen looks (lobby, win, lose) are material variants or config presets with their own colours and glow dot on the same shader. PoP: `MaterialFactory.WinBackdrop` copies `M_Backdrop`, swaps colours and uses a generated sunburst glow (`TextureFactory.BackdropRays`); `ResultsStageView` puts it on the results stage renderer; `M_Backdrop_Lose` is a red copy. A new screen variant follows the same three steps: material, texture, view field.

## Assets

- **Pattern:** `ICN_Pattern` from the dev-ready frame (`download_assets`), made seamlessly tileable ([codex-delegate](../codex-delegate/SKILL.md) if it is not), single channel, 512 or 1024, compressed.
- **Glow dot:** the blurred ellipse exported alone as a white dot on transparency, 256 px is enough.
- Generated materials come from the generator when the game has one: wire the textures there and rerun it, never hand-edit the material asset.

## Rules

- Never assign runtime RenderTextures to material assets (D3D12 page fault in the Editor).
- Art and feel values stay local (serialized), not in remote tuning.
- Check with [ui-playtest](../ui-playtest/SKILL.md) against the concept at both aspects; update the game's hero-stage wiki page.
