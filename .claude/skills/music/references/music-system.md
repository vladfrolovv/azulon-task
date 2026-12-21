# Music system template (from Piece of Peace)

The design PoP ships (`Scripts/Runtime/Audio`, 2026-10-17), as a blueprint for a new game. House architecture: plain C# controllers wired by Zenject, views are the only `UnityEngine` layer, UniRx events.

## Types

| Type | Kind | Role |
| --- | --- | --- |
| `MusicTrack` | enum | every place music plays: `None`, `Menu`, `Matchmaking`, `Match`, `MatchFinale`, `Results` (append only, assets store ints) |
| `MusicClip` | serializable | `_clip`, `_volume` (per-track trim), `_loopStart`, `_loopEnd` in seconds (0 / 0 = the whole clip loops) |
| `MusicSet` | serializable | one track: list of `MusicClip` variants, `_fallback` track, `_fadeIn` seconds |
| `AudioConfig` | ScriptableObject | `_music` sets, `_musicVolume`, `_sfxVolume`, `_musicFadeOut`, `_musicGap` |
| `AudioController` | plain C#, ProjectContext | `PlayMusic(track)`: follows fallbacks to the first set with clips, emits `MusicChanged` only when the resolved track changes; picks a variant never equal to the last one; `PinVariant(track, index)` (-1 rotates) |
| `MusicTransition` | plain C# | stages `Settled → FadingOut → Gap → FadingIn → Settled`; which clip plays and at what gain |
| `MusicDeck` | plain C# over two `AudioSource`s | intro + loop: plays 0 → `_loopEnd`, then repeats `[_loopStart, _loopEnd)` with `PlayScheduled` / `SetScheduledEndTime` on the DSP clock (sample-accurate); `IsStarted` once audio data loaded |
| `AudioView` | MonoBehaviour on the ProjectContext overlay | owns the deck, steps the transition in `Update` by unscaled time clamped to `MaxFadeStep` (1/30 s); music volume = `MusicClip.Volume × AudioConfig.MusicVolume × Settings.Music` |
| `SceneAudioController` | ProjectContext | on a scene load request, asks for that scene's music (fades under the curtain) |
| `MatchAudioController` | Gameplay scene | `MusicFor(phase)`: matchmaking → `Matchmaking`, countdown → `Match`, warning → `MatchFinale`, over → `None`, then `Results` after a delay |

## Transition rules

- Fade-out gain cos(t·π/2) over `_musicFadeOut`; silence `_musicGap`; fade-in gain 1 − cos(t·π/2) over the set's `_fadeIn`, starting only when `MusicDeck.IsStarted`.
- From silence: fade in at once, no gap.
- During a transition: a new request replaces only what plays after the gap; the outgoing track requested again fades back in from its current level; a request during a fade-in fades that track out from its current level.
- Load the requested clip's data when the request arrives; unload a faded-out or replaced clip.
- The deck lives on the ProjectContext, so music keeps playing on the audio thread through scene loads.

## Tests worth copying

Cue lookup and cooldowns, loop set changes, music switching and fallbacks, no restart on a repeat request, variant rotation and pinning, every transition stage including re-requests mid-fade, phase → track mapping.
