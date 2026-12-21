# Editing UI Toolkit screens in UI Builder

From PoP `wiki/workflows/edit-ui-in-ui-builder.md` (2026-10-23). UI Builder writes two kinds of changes: edits to a **selector** go into the `.uss` and are safe; edits to an element's **Inline Styles** go into the `.uxml` as `style="..."` and override everything, including the classes the view uses to show and hide screens. Every "screen does not open" bug in PoP was an inline `display` or `opacity` left by previewing.

## Setup

- Open the `.uxml` in UI Builder (double-click it in the Project window).
- Canvas = target panel size: select the root, Inspector → **Canvas Size** = the panel size of the target phone (PoP: 2164 x 997 for 2560x1180) or 1920 x 1080 for 16:9.

## Steps

1. **Preview a screen with classes, not Display.** Select the screen, Inspector → StyleSheet → **Style Class List**: remove `is-hidden`. To hide the lobby behind it, add `is-hidden` to the lobby; to see the header, add `is-shown`. Class edits are safe to save when the view resets classes at Start (PoP `MenuView.Start` adds `is-hidden`, removes `is-shown`, re-applies `screen--live`).
2. **Edit the selector, not the element.** In the **StyleSheets** pane click the selector that styles the element; its properties open in the Inspector and every change goes to the `.uss`. The element's Inspector lists them under **Matching Selectors**. Button rules come in groups of five (`.app .x`, `:hover`, `:active`, `:focus`, `:hover:active`): edit the group so hover or press does not snap back.
3. **Button text.** At runtime `ChunkyButton` moves text into `.btn__label`, styled by `.<button-class> .btn__label`. UI Builder never creates that child, so its preview uses the button's own selector. Change font size, outline and shadow in the `.btn__label` selector; check in Play mode.
4. **Before saving, empty Inline Styles.** On every touched element open **Inline Styles**: an overridden property has a bold name and a white bar on the left. Right-click → **Unset**. If the value is wanted, copy it into the selector from step 2 first.
5. Save (Ctrl+S), enter Play mode.

## Verify

- `check-uxml.ps1` (this skill's `scripts/`) prints `PASS`.
- Play mode: every button opens its screen, back returns, the header appears where it should.

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| A screen never opens, or the lobby stays on top | Inline `display` or `opacity` on a screen or the header | Delete the `style` attribute (step 4); a view can also clear these two at Start |
| Looks right in UI Builder, wrong in game | Inline style on a button whose text moved to `.btn__label`, or sizes tuned on another canvas size | Step 3; match canvas to the device |
| A selector change does nothing | A more specific rule wins (`.app .x:hover` beats `.x`) | Edit the `.app .x` group; check Matching Selectors |
| Fixed cards cut off at the bottom | Container shorter than the cards | Keep the container at least the card height |
