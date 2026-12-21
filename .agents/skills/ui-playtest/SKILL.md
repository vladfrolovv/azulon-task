---
name: ui-playtest
description: Use when checking a restyled Ignorant Games screen or scene in the running game against its Figma concept, for the "[Claude] Tests & Polishing" step of a Trello flow, or whenever UI, menu-scene or shader work needs to be seen in Play mode before it is reported done.
---

# Play-test a screen against its concept

Proof that the work matches the concept, in the real game. **One polish iteration at most**: capture, compare, fix the worst differences once, capture again, stop. Capture command, generator and layout files: `games/<game>.md` → **Art pipeline**.

## 1. Static checks (always)

- [figma-layout](../figma-layout/SKILL.md) `check-uxml.ps1` prints `PASS`.
- Unity compiles: after focusing the Editor (or a batch run), `%LOCALAPPDATA%/Unity/Editor/Editor.log` has no new `error CS`, no `<file>.uss (line N): warning`, no exceptions from the view.
- Generator touched: rerun it (the game's regenerate workflow).
- EditMode tests that cover the view, when they exist.

## 2. See it running (first that works)

1. **Unity MCP** (`unity-mcp`, when connected): enter Play mode, navigate to the screen through the view's API or by clicking, capture the Game view.
2. **Headless capture** when the Editor is closed: the game's capture harness (PoP `PlaytestCapture.Run`, no `-quit`), then read the shot for the screen. It cannot run while the Editor has the project open; ask the user to close it or use option 3.
3. **Hand-off:** ask the user to press Play, open the screen in each state and save Game view screenshots to named scratchpad paths; wait for the files in the background, then compare. Cover every state (locked/unlocked, selected, claimable, empty) and every transition (open, back, tab switch).
4. **Editor via computer-use** (app `Unity`), only when the user asks: Play (`Ctrl+P`), Game view at the frame resolution and at 1920x1080, click through to the screen, `zoom` into the Game view, `Ctrl+P` to stop. Screenshots cost tokens on every later turn.

Shots go to the scratchpad, never into the repo.

## 3. Compare

Capture next to the concept (`get_screenshot` of the dev-ready frame). Judge in this order: layout and proportions, sprite quality (blur, halos, wrong slicing), text (font, outline, size, overflow), colours, states, motion. Check 16:9 and the tall frame aspect: nothing overflows or overlaps.

## 4. One iteration

Fix the most visible problems in a single pass (USS values, sprite re-export, slicing), capture once more, stop. What still differs goes into the report and, if it is real work, a comment on the Trello card.
