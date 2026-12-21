---
name: concept-design
description: Use when conceptualising or pitching a new mechanic, special object, ult, pickup, mode, meta or economy feature, or system for an Ignorant Games game, when asked to "write a concept", brainstorm or design a feature grounded in the current game, or before planning the implementation of an idea that has no concept page yet.
---

# Concept design

## Overview

A concept is a design proposal written into the wiki as a draft concept page. It is grounded in how the game works today, explicit about what is proposed, and ends with the decisions a human must make. It is judgment-heavy work, so run it on opus:

- If you are not on opus and can dispatch agents, dispatch `wiki-auditor` with this skill.
- If you cannot dispatch (for example, you are a subagent), write the concept yourself and name your model in the reply.

When the idea is still vague and the user wants to explore it interactively, run `superpowers:brainstorming` or `ce-brainstorm` first. This skill produces the wiki artifact.

## Procedure

1. **Name the problem.** State the player-facing problem the idea solves, citing evidence: *Open questions* on concept pages, `wiki/sources/` playtests, `wiki/reference/known-issues-and-drift.md`. If the user named none, infer the most likely one from that evidence. State it at the top of the page as an assumption and ask the user to confirm it in your reply; do not stop.
2. **Ground it.** Read `wiki/overview.md` and the concept pages it touches. Check the constraints below against their owning pages.
3. **Scaffold the page.**
   `python wiki/_tools/wiki.py new concept <slug> --title "<Name> (proposed)" --summary "..." --status draft`
   A draft concept gets the proposal template:

   | Section | Contents |
   | --- | --- |
   | Problem | The problem the idea solves |
   | Player-facing rule | Numbered and testable |
   | Numbers | Proposed value and proposed home: config field plus remote key, or local |
   | Derived numbers | Arithmetic, labelled as such |
   | How it is implemented | Every touchpoint, linked |
   | Bot behaviour | How bots use it and how they are beaten by it |
   | Design intent | How it fits the pillars |
   | Alternatives considered | And why not |
   | Open questions | Numbered decisions for a human |
   | Related | |

   Give the page no `sources` until it is built.
4. **Fill in every section.** Use the names from `CONCEPTS.md`.
5. **Label proposals.** Everything that does not exist yet says "proposed". Facts about today link to their owning page.
6. **Link it in.** Add an inbound link from the concept page it extends, so it is not an orphan. Log with `python wiki/_tools/wiki.py log concept "<Name> (draft)" --pages <pages> --by "<agent> (<model>)"`.
7. **Reply** with a summary and the 2–4 decisions the human must make.

## Constraints to check

Every game lists its constraints in `wiki/overview.md` (pillars, hard rules) and in the hard rules of its `CLAUDE.md`; each constraint names its owning page. Check the concept against every one. Typical families:

- the score or economy balance the design targets;
- match format, slots and caps;
- controls and the one-ability-per-character style limits;
- bots: they must play it and must not play it perfectly;
- runtime architecture rules (one tickable, pure-math collision, rendering rules, generated assets);
- balance values get remote keys, art and feel values stay local;
- glossary invariants; name new things per `CONCEPTS.md`;
- mobile-first performance (profile on mid-range Android).

PoP's full list: [references/pop-constraints.md](references/pop-constraints.md).

## After the human decides

Accepted choices become a decision record (`decisions/`, status proposed, then accepted). The implementation plan goes through `ce-plan`, which writes `wiki/plans/`. When the feature ships, the `wiki-sync` skill flips the concept to `current`, adds `sources`, and writes the system page.

## Common mistakes

| Mistake | Instead |
| --- | --- |
| A new score source that breaks the target split (PoP: thirds) | Check scoring first; prefer levers on existing sources |
| Forgetting bots | A bot behaviour section and its tells |
| Numbers with no home | Each gets a config field or "local" |
| Presenting proposals as facts | "(proposed)" in the title and on every new element |
| One option only | *Alternatives considered*, with why not |
| `sources` on a draft | Add them when it is built |
