---
name: wiki-query
description: Use when answering any question about the game in an Ignorant Games game repo with a `wiki/` (how a mechanic, system or workflow works, what a number is, where a value is set or changed, why something was built a certain way) before reading code to answer it.
---

# Wiki query

## Overview

The wiki in `wiki/` is the compiled knowledge of this repo. Answer from it first, verify against code only where it matters, and file valuable answers back so the next agent does not repeat the digging.

## Procedure

1. Read `wiki/index.md`. Pick candidate pages from their summaries.
2. If the index is not enough, run `python wiki/_tools/wiki.py search <words> --lines`. For a code file, run `python wiki/_tools/wiki.py pages-for <path>`.
3. Read at most three pages. Follow their links only when the answer needs it.
4. Check freshness with `python wiki/_tools/wiki.py stale`. If a page you rely on is listed, verify the specific claim in the code it links to.
5. Answer in the shape below.
6. File the answer back when either of these is true:
   - it combined two or more pages, or
   - you had to read code the wiki did not cover.

   Fold a short answer into the owning page. Write a longer one as `wiki/queries/<slug>.md` with `python wiki/_tools/wiki.py new query <slug> --title "..." --summary "..." --sources <code paths>`. Then log it with `python wiki/_tools/wiki.py log query "<question>" --pages <pages> --by "<agent> (<model>)"`.

## Answer shape

- **Answer**: the direct answer, 1–5 sentences, with numbers.
- **Where it lives**: only for "where do I change X" questions. See the next section.
- **Sources**: the wiki pages used, plus the code files they cite for this answer.
- **Confidence**: one of `from wiki`, `wiki verified against code`, `page stale, verified in code`, or `not in wiki`.

## Where values live

House stack (Unity config assets plus remote tuning). Take this from the reference pages (`reference/*-config.md`, `reference/remote-config-keys.md`), never from a C# field initializer alone:

1. **The `.asset` value ships.** Script defaults only apply when the asset lacks the field.
2. **A remote key overrides the asset** when remote config is enabled.
3. **A debug-console override wins** in the Editor and dev builds (PoP: SRDebugger Balance sliders).

The answer to "where do I change it" is the asset field (or the remote key), then how to verify it: the game's tuning workflow (PoP `workflows/tune-balance.md`).

## Delegation

As an orchestrator protecting your context, dispatch the `wiki-scout` agent (haiku) with the question and use its reply. Escalate to reading code yourself only when the scout returns `not in wiki` or `page stale`.

## Common mistakes

| Mistake | Instead |
| --- | --- |
| Grepping code before opening `index.md` | Index first; code for verification |
| Citing `File.cs:123` only | Cite the wiki page and the file; line numbers drift |
| "Change the default in the `.cs`" | The asset value ships; see *Where values live* |
| Trusting a stale page | Run `stale`, verify the load-bearing claim |
| Leaving a hard-won answer in chat | File it back and log `query` |
