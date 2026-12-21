---
name: wiki-sync
description: Use after changing game code, config assets, shaders, UI, generator code, tests or a documented workflow in this repo, before reporting the task as done, including when the user is in a hurry or the change looks too small to document, and whenever a hook names wiki pages to review.
---

# Wiki sync

## Overview

A change is done when the pages that describe it are true again. Agents answer from the wiki first, so a page that lags the code becomes a wrong answer for the next agent.

## Procedure

1. **List what changed.** `git status --short`, or the files you edited.
2. **Find the covering pages.** Run `python wiki/_tools/wiki.py pages-for <changed paths>`.
3. **Find every copy of each changed fact.** Numbers get copied beyond the covering pages, so `pages-for` alone misses copies.
   - Grep the field, the remote key, the getter and the human label together:
     (PoP example) `grep -rniE "_respawnDelay|respawn_delay|RespawnDelay|respawn delay" wiki --include=*.md`
   - Grep statements that summarise differences, such as `grep -rn "script default" wiki`. A change can make "the only place they differ is X" false.
4. **Edit by exact line.** Never global-replace a number; the same `2.5 s` means unrelated things on other pages.
5. **Keep one home per fact.**
   - The owning page states the value: the concept page for player-facing rules, the reference page for config tables. If no page clearly owns it, the reference config page does.
   - Replace duplicate copies with a link to the owner. If restructuring is out of scope, update every copy and note the duplication in the log so the auditor can fold it.
   - Shipped values: change the `.asset` (it ships) and keep the C# initializer equal to it, so new or regenerated assets agree. If they must differ on purpose, record the difference on the reference page and in `wiki/reference/known-issues-and-drift.md`.
6. **Cover new code.**
   - A new file goes into the owning page's `sources`; `wiki/reference/code-map.md` lists files no page covers.
   - A new system gets a page (skill `write-docs`).
7. **Finish the pages.** Bump `updated:` on each changed page, then `python wiki/_tools/wiki.py lint <pages>` until there are zero errors.
8. **Log.**
   `python wiki/_tools/wiki.py log update "<what changed>" --pages <pages> --sources <changed code> --by "<agent> (<model>)" --note "<what was not verified>"`
9. **Reply** with one line: `Wiki: updated <pages>; doc-neutral: <pages the hook named that do not mention the change>`, or `Wiki: doc-neutral (<why>)`. Name any verification the workflow page asks for that you skipped (for example, the `[SIM]` runs in `wiki/workflows/tune-balance.md`).

## What needs a page update

| Changed | Update |
| --- | --- |
| A shipped value (`.asset` field, remote key) | Concept or reference page that owns the number |
| A rule, formula or state machine | Concept page (player view) and system page (how) |
| Tick order, events, public API between controllers | System page; `systems/match-loop.md` for the tick chain |
| An invariant or gotcha discovered or broken | System page *Gotchas*; a `solutions/` page if it cost real debugging (`ce-compound`) |
| Commands, generator steps, test harness | Workflow or system page |
| A pure rename or refactor with no behaviour change | Nothing. Reply "doc-neutral", plus the `sources` paths if files moved |

## Rationalizations

| Excuse | Reality |
| --- | --- |
| "The user is in a hurry" | Page edits take a minute. Skip heavy verification (Unity runs), not the docs, and say what you skipped. |
| "The change is tiny" | Numbers are tiny changes, and they are what goes stale. |
| "I'll document it later / in another PR" | Same change or never. The Stop hook asks anyway. |
| "Only the C# default changed" | The asset ships. If the default and the asset now differ, document the mismatch. |
| "pages-for found nothing, so no docs" | Grep the field and key too. If nothing mentions it, the code-map shows the file is uncovered; add it to `sources`. |

## Delegation

For large diffs, dispatch the `wiki-writer` agent (sonnet) with the diff, the `pages-for` output and this procedure. Check its lint result before you report done.
