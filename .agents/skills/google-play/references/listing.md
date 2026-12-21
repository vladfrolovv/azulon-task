# Store listing

Play Console → Grow → Store presence → Main store listing. Default language en-US.

## Specs

| Field | Limit | Our rule |
| --- | --- | --- |
| App name | 30 chars | game title only, no keywords spam |
| Short description | 80 chars | one sentence: core action + hook, no emoji, no "best/#1/free" |
| Full description | 4000 chars | **short**: hook line, 4 bullets of gameplay, one line "Free to play with optional in-app purchases and ads." (~400 chars) |
| App icon | 512×512 PNG, 32-bit, ≤ 1 MB | the game's own icon resized, never redrawn |
| Feature graphic | 1024×500 PNG/JPEG, no alpha | composed key art: characters + title, see recipe |
| Phone screenshots | 2–8, PNG/JPEG ≤ 8 MB, 9:16 or 16:9, sides 320–3840 px | 6 × 1080×1920 with caption on top |

## Texts

Template (fill from the real mechanics, nothing the game does not do):

```
<One-line hook: who you are and what you do.>

- <Core verb 1: how>
- <Core verb 2>
- <Core verb 3>
- <Progression / meta>

Free to play with optional in-app purchases and ads.
```

Save to `StoreListing/GooglePlay/listing_en-US.md` with sections App name / Short description / Full description, and post short + full in fenced blocks. Check lengths with a script, not by eye.

## Icon

```bash
python -c "from PIL import Image; Image.open('Assets/Resources/icon.png').convert('RGB').resize((512,512), Image.LANCZOS).save('StoreListing/GooglePlay/icon_512.png', optimize=True)"
```

Find the icon in Player Settings / `Assets/Resources/icon.png` / the generator; ask only if none exists.

## Screenshots

1. Capture gameplay at 1080×1920 with the game's capture harness (Vampire Cats: `RooftopsCapture`, writes `r*.png`). If the editor is open on the project, batch mode cannot run: reuse the latest capture folder (check its timestamp against the branch) or ask the user to close the editor.
2. Build a contact sheet for yourself, pick 5–8 shots: core verb, transformation / signature moment, aiming, hit, progression menu, fail / retry screen.
3. Write `StoreListing/tools/screenshots.json` and run [frame_screenshots.py](../tools/frame_screenshots.py):

```bash
python frame_screenshots.py screenshots.json <captures dir> StoreListing/GooglePlay/screenshots
```

```json
{
  "font": "C:/Windows/Fonts/seguibl.ttf",
  "top": [64, 26, 98], "bottom": [16, 8, 34], "glow": [255, 120, 190], "border": [255, 214, 236],
  "colors": [[255, 255, 255], [255, 196, 90]],
  "shots": [
    {"file": "r02_transform", "lines": ["TAP TO TURN", "CAT & VAMPIRE"], "box": [110, 342, 970, 1680]}
  ]
}
```

- `box` crops the source (left, top, right, bottom) at aspect 9:14 (900×1400 window): zoom on the action, cut debug overlays (FPS counter, debug buttons). Full frame without the bottom debug strip: `[0, 0, 1080, 1680]`.
- Captions: 2 lines, ≤ 14 chars each, imperative verbs, uppercase. Only glyphs the font has (no arrows; `&` instead).
- Look at every output before sending; send each file separately.

## Feature graphic

Recipe (Vampire Cats: `StoreListing/tools/feature_graphic.py` + `render_hero.py` in its repo):

1. Render the characters from the source `.blend` with transparent film (`render_hero.py`: hides other meshes, poses an action frame, key/fill/two rim lights, AgX, 1600²).
2. Compose at 2048×1000, downscale to 1024×500: night gradient, moon/glow, stars, silhouettes, ground line, characters with a soft outline halo and contact shadow, title on the left in the caption font, light vignette.
3. Keep faces and title inside the central safe area (Play may crop or overlay a play button in the middle-bottom on some surfaces).
4. Preview images can show compositing ghosts that are not in the file: verify suspicious areas by pixel values before redoing.
