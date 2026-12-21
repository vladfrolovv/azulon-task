---
name: write-docs
description: Use when creating, rewriting, splitting or restructuring any page under wiki/ (system, concept, workflow, decision, reference, solution, source or query), when documenting a new system or feature, or when lint or a reviewer flags a page as unclear, duplicated, orphaned or too long.
---

# Write docs

## Overview

A wiki page is read cold by an agent arriving from `wiki/index.md`. It must answer fast, prove its claims with links to code, and own its facts without copying them. The full contract is in `wiki/SCHEMA.md`; this skill is the working checklist.

## Choose the page

| Question the page answers | Folder / type |
| --- | --- |
| What is the rule for players, and why? | `concepts/` concept |
| How does subsystem X work in code? | `systems/` system |
| How do I do task Y, step by step? | `workflows/` workflow |
| Why did we choose Z over alternatives? | `decisions/` decision (status proposed or accepted) |
| What are all the values or keys? | `reference/` reference |
| What went wrong and how was it fixed? | `solutions/<category>/` (prefer running `ce-compound`) |
| What does source S say? | `sources/` (skill `wiki-ingest`) |
| What is the answer to a recurring question? | `queries/` (skill `wiki-query`) |

Check first that no page already covers it: `python wiki/_tools/wiki.py search <words>`. Extend an existing page before creating a new one.

## Create

```
python wiki/_tools/wiki.py new <type> <slug> --title "Title" --summary "What a reader learns here" --sources <repo-relative paths> --status current
```

It writes valid frontmatter, quoting values that contain `: `, and the template headings for the type. Fill in every section, or delete the ones that truly do not apply.

## Writing recipe

1. **Summary**: one line, at most 220 characters, saying what a reader learns. It becomes the page's line in `index.md`.
2. **First paragraph**: the direct answer or definition.
3. **Numbers** carry their home (PoP example): ``2.5 s (`MatchParametersCollection._respawnDelay`, remote `respawn_delay`)``. Player-facing numbers live on concept pages and config tables on reference pages; everywhere else, link.
4. **Code citations** are relative links plus a symbol (PoP example): [`StreamController`](../../<unity_dir>/Assets/<Game>/Scripts/Runtime/Abilities/StreamController.cs) `.FirstBody`. No line numbers.
5. **Fact versus inference**: unverified statements are marked *(unverified)* or go under *Open questions*. Contradictions with code or design are stated, with evidence.
6. **Links** are relative markdown links only. From `wiki/<folder>/` to code: `../../<unity_dir>/...`. From `wiki/solutions/<category>/`: `../../../<unity_dir>/...` (`unity_dir` from `wiki/_tools/wiki.json`).
7. **Related** closes the page, with at least two links. Also add a link *to* the new page from its parent or sibling page, so it is not an orphan.
8. **Length** stays under about 300 lines. Split a page when it serves two audiences, such as player rules and implementation.
9. **`sources`** lists the code the page is compiled from: folders for system pages, files for narrow pages. Drafts and proposals have no `sources`.

## Finish

- `python wiki/_tools/wiki.py lint <page>` must show zero errors. Fix warnings about orphans and long summaries.
- Log with `python wiki/_tools/wiki.py log update "<title>" --pages <page> --by "<agent> (<model>)"`. Use op `decision` for decision pages.
- `index.md` and `reference/code-map.md` regenerate themselves. Never edit them.

## Common mistakes

| Mistake | Instead |
| --- | --- |
| Restating a number another page owns | Link to the owner |
| `File.cs:120` citations | File link plus symbol name |
| A page that narrates history | Present-tense behaviour; history goes in `log.md` and `reference/history.md` |
| Speculation stated as fact | *(unverified)* or *Open questions* |
| New page with no inbound link | Link it from its parent or sibling page |
| Unquoted `summary: A: B` | Quote values containing `: ` (lint catches it) |
