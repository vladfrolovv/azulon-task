# Piece of Peace: constraints a concept must respect

Worked example for the *Constraints to check* step. Owning wiki page in brackets (PoP repo, `wiki/`).

- Scoring balance: kills, objects and circle each earn about a third [concepts/scoring.md].
- Match length and 9 slots; the 10-colour liquid palette caps owners [concepts/match-format.md, concepts/liquid-and-footing.md].
- Twin-stick controls and aim assist; one ult per runner [concepts/controls.md, concepts/substance-and-ults.md].
- Dash and spawn invulnerability make bodies transparent [decisions/invulnerable-bodies-are-transparent.md].
- Bots must play it and must not play it perfectly [systems/bot-ai.md].
- One tickable: pick a slot in the tick chain [systems/match-loop.md].
- Pure-math collision, no physics [decisions/pure-math-collision.md].
- Liquid map drawing rules: CommandBuffer, no runtime RenderTextures on assets [systems/liquid-map.md].
- Generated assets: prefabs and arena come from the generator [systems/project-generator.md].
- Balance values get remote keys; art and feel values stay local [workflows/add-a-tunable.md].
- No neutral damage source exists yet; kill credit falls back to the last attacker [systems/combat.md].
- Glossary invariants, such as stun being puke-only; name new things per the glossary [CONCEPTS.md].
- Mobile-first performance (no page yet; profile on mid-range Android).
