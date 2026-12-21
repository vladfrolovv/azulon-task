---
name: sound-design
description: Use when working on an Ignorant Games game's sound effects - generating or replacing SFX with ElevenLabs, processing clips with ffmpeg, naming and wiring sound ids, the sound sheet or the Drive Sound folder, or when the user sends a sound effect to put in the game. Music has its own skill, music.
---

# Sound design

The game's sound brief, rejected directions, output folders, levels, sheet and Drive folder: `games/<game>.md` → **Sound**. The engineering contract (sound ids, cues, music sets, controller, view) is the game's audio wiki page; read it first. This skill is the craft and the pipeline on top.

**You cannot listen.** Judge clips by measurements (loudness, silence, repetition, loop match) and say so. Every new sound or loop ends with "check it by ear" for the user.

## House sound

- Mobile, phone speakers, long sessions: **smooth, soft, pleasant, never noisy.** Avoid hiss, harsh highs, sub rumble and long tails.
- Clear feedback beats realism: a bright tick on a hit, a short chime on a kill, a soft "oof" when hurt.
- Only the local player's sounds are heard in a match, except match-wide moments.

## SFX (ElevenLabs)

1. Use the **full** ElevenLabs connector (it takes `duration_seconds`, `prompt_influence`, `loop`; the restricted one has no flows for this). Model `eleven_text_to_sound_v2`, one take per node.
   - Start runs in batches of at most 5; more return 429.
   - Status results are large: fetch them through `creative_get_flow_run_status` and read the saved file.
2. **Prompt.**
   - Start with a shared context line built from the game's brief, for example "Mobile game sound effect for a cute, colorful paint-splat arena game, smooth, soft and pleasant, no harsh noise: ".
   - Then one sound: source → action → material → character, under 450 characters.
   - `prompt_influence` 0.7 and an explicit duration (0.3–1.5 s for UI, up to 3 s for jingles). `loop: true` for loops.
3. **Process** with ffmpeg into the game's SFX folder as `<sound id>.mp3`:
   - `highpass=f=90,lowpass=f=11000`;
   - one-shots: `silenceremove` on the head, an 8 ms fade-in, a per-sound cap and a 0.2 s fade-out;
   - `loudnorm=I=-20:TP=-3`, mono, 44.1 kHz.

   Name files by the snake-case sound id (`sfx_` prefix optional, `_2` for variants) so a generator can map clips by name.
4. Keep the raw takes outside the repo (folder on the game page) and upload the processed set to the Drive `Sound` folder.
5. Update the game's sound sheet (columns on the game page): prompt, settings, ElevenLabs link, Drive link.

## Music

Loops, loudness, transitions and the music player: skill [music](../music/SKILL.md).

## Verify and record

- EditMode audio tests; after touching bindings, a short capture run and a grep of the log for `ZenjectException` (commands on the game page).
- Update the game's audio wiki page (and the debug-console page for cheats), append `wiki/log.md`.
- Commit on the audio branch. Push or open a PR only when the user asks.
