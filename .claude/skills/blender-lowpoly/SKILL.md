---
name: blender-lowpoly
description: Use when modelling, re-texturing or exporting low-poly 3D assets for an Ignorant Games Unity game in Blender (arena props, gameplay scene dressing, menu scene pieces) through the Blender MCP, building the shared colour-palette texture, moving assets from Blender to Unity, or when a Trello flow step mentions Blender, colour palette or "Replace Existing Assets in Unity".
---

# Low-poly assets in Blender

House art direction: **everything low poly, textured only by a shared colour palette.** Detail comes from geometry, not textures. Art folders, palette size and post-processing limits: `games/<game>.md` → **Art pipeline**.

## Prerequisites

- Blender running with the MCP add-on connected (`mcp__Blender__*` tools; load them with ToolSearch). If the tools fail or are missing, stop and ask the user to start Blender and connect the MCP. Inspect the scene before changing anything (`get_objects_summary`); never delete objects without asking.
- The concept for the scene (Figma concepts section, PoP `Gameplay - ENV`) and the Codex extraction sheet, if the card has one.

## Palette

- One `Palette.png`, **1024x1024**, made in Figma as a grid of flat swatches picked from the concept (plus a light and a dark shade of each main colour for fake shading). Export 1x; import in Unity with point filtering, no mipmaps and the lowest compression that keeps swatches flat.
- UVs: every face's UVs collapse into the middle of one swatch (scale UVs to near zero, move onto the swatch). Recolouring a face = moving its UVs to another swatch.
- Palette UVs make Unity's generated tangents degenerate: an outline shader that encodes normals in tangent space needs orthonormalised tangents (PoP `OutlineNormalsPostprocessor`, version 3).

## Modelling

- Start from primitives, keep counts low (props: tens to a few hundred tris), flat shading, no subdivision, no bevel modifier unless one segment.
- Add detail with **knife cuts** that create new faces, then colour those faces by palette UVs (stripes, labels, dents, wear).
- Apply transforms, origin at the base centre, +Y up in Unity (export Y up, forward -Z), metre scale matching the prop it replaces.
- Name objects after the Unity asset they replace.

## Into Unity

- Export FBX (selected objects, apply modifiers, no animation for props) into the game's art folder; one shared palette material.
- If scenes and prefabs are generated: point the generator at the new meshes, rerun it, never hand-edit `.unity` / `.prefab` YAML.
- Collision rules of the game hold (PoP: pure-math collision, keep footprints equal to what the arena expects or update its data).
- Lighting and post-processing to match the concept: lightest effects only, **no bloom, blur or chromatic aberration** (`unity:urp-postprocessing`).
- Check with [ui-playtest](../ui-playtest/SKILL.md) (gameplay shots from the capture harness).
