---
name: wiki-ingest
description: Use when new knowledge arrives for the game and should enter the knowledge base (a design document, playtest or meeting notes, a pasted chat, feedback, analytics, an external article, a merged PR, learnings from a finished session), when the user says "add this to the wiki/knowledge base", or when a file in wiki/raw/ has no wiki/sources/ page.
---

# Wiki ingest

## Overview

A source is read once, and its knowledge is compiled into the pages it affects. Raw stays verbatim and immutable. The wiki records what the source claims, how that compares with the code, and where it matters.

## Procedure

1. **Store the source verbatim.**
   - Text or files from a person go to a new `wiki/raw/YYYY-MM-DD-<slug>.<ext>`, dated by when the source happened (the playtest date), or today if that is unknown. Never paraphrase inside `raw/` and never edit an existing raw file; a hook blocks it.
   - PRs, commits and sessions are referenced by link or hash, not copied.
2. **Extract the claims:** facts, observations, numbers, decisions, requests. Note provenance gaps: build or commit, who, sample size, date.
3. **Check each claim.** Find its owning page (`wiki/index.md`, `python wiki/_tools/wiki.py search <words>`), then check it against the code that page cites. Verdict: `consistent`, `contradicts code`, `perception` (a subjective feel compared with the shipped value), `new`, or `unverifiable`.
4. **Write the source page.** Scaffold it with `python wiki/_tools/wiki.py new source <date>-<slug> --title "..." --summary "..." --sources wiki/raw/<file> --status current`, then fill in:
   - *What it is*: provenance and gaps.
   - *Key claims*: a table of claim, what the code and wiki say, and the verdict.
   - *Where it lands in the wiki*.
   - *Contradictions with code*.
   - *Related*.

   Set `sources:` to the raw file only. A snapshot must not go stale when code changes.
5. **Update the affected pages** (usually 3–15): Design intent, Open questions, Gotchas, decisions. Write each observation once, on the page that owns the topic, and link it from the others. Link each addition back to the source page.
   - Do not change a shipped number because a source says so; numbers change in code.
   - Record a proposed number as a proposal.
6. **Compare design with implementation.** For a design document or GDD, dispatch the `wiki-auditor` agent (opus) to compare the design with the implementation. It updates the concept pages' *Design intent* and `wiki/reference/known-issues-and-drift.md`.
7. **Update the glossary.** Add new terms to `CONCEPTS.md`, following its format: definitions only, no paths or numbers.
8. **Close out.**
   - `python wiki/_tools/wiki.py lint <pages>` until there are zero errors.
   - `python wiki/_tools/wiki.py log ingest "<source title>" --pages <pages> --sources <raw path or PR> --by "<agent> (<model>)" --note "<contradictions found>"`

## Reply shape

- Pages created and updated.
- Claims that contradict the code.
- Questions for the source's author (missing build, sample, context).

## Common mistakes

| Mistake | Instead |
| --- | --- |
| Summarising the note into `raw/` | Raw is verbatim; the summary goes in `sources/` |
| Editing a config value because testers asked | Record a proposal under Open questions |
| Source page listing code in `sources` | Only the raw file; a snapshot does not track code |
| Treating six testers as data | Say "anecdote" and name what would measure it |
| Only writing the source page | The value is in updating the pages it affects |
