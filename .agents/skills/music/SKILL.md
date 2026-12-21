---
name: music
description: Use when adding, replacing, trimming, looping or levelling music in an Ignorant Games Unity game, when the user sends a track (mp3, wav, ogg) to put in the game, when choosing which track plays where (menu, matchmaking, match, results), changing music transitions or loudness, building the music player for a new game, or when a loop has a gap, a click or sounds repetitive.
---

# Music

Tracks, folders, levels and fade timings of the game: `games/<game>.md` → **Sound**. Engineering contract: the game's audio wiki page (PoP `wiki/systems/audio.md`). A new game without a music player builds it from [references/music-system.md](references/music-system.md). SFX are [sound-design](../sound-design/SKILL.md).

**You cannot listen.** Judge by measurements (loudness, seam match, phase correlation, length) and say so. Every new loop ends with "check it by ear" for the user.

## Bake every loop

Never import a raw download, and never loop an MP3 (encoder padding puts a gap in the seam). [scripts/music.py](scripts/music.py) needs `ffmpeg` on PATH and `numpy`:

```
python -I <skill>/scripts/music.py analyze <files>
python -I <skill>/scripts/music.py bake <src> <music folder>/mus_<track>[_N].ogg [--start-search 20 --min-length 34]
```

`analyze` prints length, where sound starts and ends, the usable end before any fade-out, LUFS, tempo and the best raw repeat.

`bake`:

1. trims the silent head and cuts before any fade-out;
2. searches a loop start (up to `--start-search` s in, default 6) and a loop end (in the last `--search` s, default 25, at least `--min-length` s long, default 20) whose last beats match the head in timbre (24-band log spectra) and rhythm, then aligns the phase by raw correlation;
3. bakes the crossfade into the file: linear when the audio truly repeats (phase corr > 0.7), equal-power otherwise, two beats long (0.75–2 s, `--fade` overrides);
4. normalises to `--lufs` (default -18) with a sample peak at or below `--ceiling` (default -1 dBFS);
5. writes Vorbis q`--quality` (default 6).

The file then loops on its own (loop points 0 / 0). Read the report line:

| Report | Meaning | Do |
| --- | --- | --- |
| timbre match < ~0.7 | weak seam | widen `--start-search` to skip the intro, or `--search` |
| phase corr > 0.9 | seamless repeat | nothing |
| loop < 30 s | feels repetitive in a 3-minute match | raise `--min-length` |
| gain far below 0 dB and peak near ceiling | dense master | fine; the ceiling wins over the LUFS target |

## Rules

- **Content:** instrumental, steady energy, loop ≥ 30 s. A finale track is the match style, denser.
- **Loudness:** every track at -18 LUFS; per-track trims (`MusicClip._volume` in PoP: bright chiptune 0.85, matchmaking 0.9) and the master music / SFX volumes are on the game page. Sustained SFX loops sit lowest so they do not cover the music.
- **Import:** OGG Vorbis, compressed in memory, load in background, no preload (PoP: an `AssetPostprocessor` on the music folder).
- **Names:** `mus_<snake track>`, `_2`, `_3` for variants. One match plays one variant; variants rotate between matches and never repeat back to back.
- **Transitions are sequential, never crossfades:** fade-out (cos, PoP 1.5 s), a gap of silence (0.6 s), fade-in of the new track from its start (1 − cos, 2.5 s). From silence the fade-in starts at once. A repeat request never restarts a track; a track that is fading out, requested again, comes back from its current level.
- **Timing:** request the next scene's music when its load is requested, so the old track fades under the loading curtain. Request the match track at the countdown, not at Go: fade-out + gap fit in a 3 s countdown and the music swells into Go. At match end fade to silence so the win / lose stinger plays alone, then results music after a delay.
- **Fades step on unscaled time clamped per frame** (PoP 1/30 s), so a load hitch slows the transition instead of skipping it.

## Wiring

1. Put the `.ogg` files in the music folder and let Unity import them (an EditMode run is enough) to get each `.meta` GUID.
2. Add the variants to the audio config (PoP `Configs/AudioConfig.asset` `_music`: `_clip` with `fileID: 8300000`, `_volume`, `_loopStart`, `_loopEnd`), or rerun the generator if it fills music sets by file name.
3. Debug cheats to pin and step variants (PoP SRDebugger: Match Music, Next Match Music).

## Verify and record

- EditMode audio tests (PoP `AudioTests`: music switching, fallback, sequential transition, phase mapping, pinning).
- After touching bindings: a short capture run, grep the log for `ZenjectException`.
- Update the game's audio wiki page and the game page **Sound** row, append `wiki/log.md`.
- Raw downloads stay outside the repo (folder on the game page); processed set to the Drive `Sound` folder; sheet row updated.
