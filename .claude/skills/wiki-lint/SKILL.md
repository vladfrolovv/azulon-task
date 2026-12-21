---
name: wiki-lint
description: Use when asked whether the project documentation or wiki is healthy, up to date or trustworthy, before a release or after a large refactor, when the session briefing reports wiki lint errors or stale pages, or on a periodic wiki maintenance run.
---

# Wiki lint

## Overview

Health is measured, not eyeballed. A mechanical pass (tool) finds broken structure. A semantic pass (reading code) finds pages that are well-formed but wrong. Report both, fix what is safe, and escalate the rest.

## Procedure

1. **Setup health**: `python wiki/_tools/wiki.py doctor`. This checks the hooks, skills, agents, CLAUDE.md contract and compound-engineering config.
2. **Mechanical pass**: `python wiki/_tools/wiki.py lint --stale`.
   - Errors (broken links, missing sources, bad frontmatter, outdated index or code map, bad log headings) must reach zero. Fix them, or dispatch the `wiki-writer` agent (sonnet) with the list.
   - Warnings (orphans, long pages, type or folder mismatches, stale pages) go into the report. Fix stale pages via the `wiki-sync` skill.
   - Coverage: the "Not covered by any page" list in `wiki/reference/code-map.md`.
3. **Semantic pass**: dispatch the `wiki-auditor` agent (opus) with the scope (whole wiki, or the pages touched since the last `lint` entry in `wiki/log.md`). It verifies load-bearing claims against code, checks that numbers agree across pages, and updates `reference/known-issues-and-drift.md` and `CONCEPTS.md`.
4. **Log**: `python wiki/_tools/wiki.py log lint "<scope>" --pages <changed> --by "<agent> (<model>)" --note "<errors fixed, claims checked, claims fixed>"`.

## Report shape

| Check | Result | Fixed | Needs a human |
| --- | --- | --- | --- |
| Setup (`doctor`) | | | |
| Lint errors | | | |
| Stale pages | | | |
| Uncovered code files | | | |
| Claims checked / wrong | | | |
| Drift vs CLAUDE.md / design | | | |

End with at most five follow-ups, most important first.

## Common mistakes

| Mistake | Instead |
| --- | --- |
| Judging health by skimming pages | Run `doctor` and `lint --stale`; numbers first |
| Hand-editing `index.md` or `code-map.md` | They are generated; `python wiki/_tools/wiki.py index` |
| "Looks fine" without opening code | The semantic pass samples claims and opens the cited code |
| Generic advice (commit, expand README) | Findings tied to wiki pages and code evidence |
| Forgetting the log entry | `wiki.py log lint ...` |
