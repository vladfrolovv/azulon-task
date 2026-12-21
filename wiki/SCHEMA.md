---
title: Wiki schema and conventions
type: schema
summary: How this LLM-maintained wiki is organised, how pages are written, and how agents ingest, query, sync and lint it.
updated: 2026-12-21
status: current
---

# Wiki schema and conventions

This wiki is the shared, persistent memory of every human and agent working on Azulon Task. It follows Andrej Karpathy's *LLM Wiki* pattern: instead of re-deriving knowledge from code on every question, agents read sources once, compile what they learn into interlinked markdown pages, and keep those pages current. Knowledge compounds; bookkeeping is the agents' job.

The design rationale lives in the [vault template README](https://github.com/IGNORANT-Games/ignorant-games-vault/blob/main/templates/game-repo/README.md) and in the reference game's spec ([Piece of Peace knowledge-base spec](https://github.com/IGNORANT-Games/piece-of-peace/blob/development/wiki/plans/2026-09-29-knowledge-base-spec.md)). This page is the operating contract.

## Three layers

| Layer | Where | Who writes | Rule |
| --- | --- | --- | --- |
| Raw sources | [`wiki/raw/`](raw/README.md), plus the code itself | Humans (design docs, notes, references); code by engineers | Immutable. Agents read, never edit. A pre-edit hook blocks changes to existing raw files. |
| Wiki | every other folder under `wiki/` | Agents (humans may edit too) | Agents own upkeep: summaries, cross-links, contradictions, staleness. |
| Schema | this file, [`CLAUDE.md`](../CLAUDE.md), the `wiki-*` skills (vault `skills/`) | Humans and agents together | Changes need a log entry (`refactor`). |

Ground truth order: **code > raw sources > wiki**. The wiki is a compiled cache of understanding. When a page disagrees with the code, the code wins and the page gets fixed in the same change.

## Layout

| Folder | `type` | Holds | One page per |
| --- | --- | --- | --- |
| `overview.md` | overview | The one-screen map of the game and the codebase | project |
| `concepts/` | concept | Game-design rules and cross-cutting ideas: the *what* and *why* | mechanic or idea |
| `systems/` | system | Runtime subsystems: the *how*, with code links | subsystem (roughly a `Runtime/<Feature>` folder or a tight group of them) |
| `workflows/` | workflow | Procedures: build, test, tune, capture, add things | task |
| `decisions/` | decision | Architecture decision records | decision |
| `reference/` | reference | Lookup tables: configs, keys, packages, bindings | table family |
| `solutions/` | solution | Compounded learnings: bugs solved, patterns, conventions. Written in the `ce-compound` format, in category subfolders | learning |
| `sources/` | source | Summary of one raw source and where it landed in the wiki | raw file |
| `queries/` | query | Answers worth keeping, filed back after a question | question |
| `plans/`, `brainstorms/` | plan, brainstorm | Working docs from compound-engineering `ce-plan` / `ce-brainstorm` | effort |
| `raw/` | — | Immutable sources | — |
| `index.md` | — | Generated catalog plus the code-to-pages map. Never edit by hand | — |
| `log.md` | — | Append-only history of wiki operations | — |
| `_tools/` | — | `wiki.py`: index, lint, stale, search, hooks | — |

The glossary is [`CONCEPTS.md`](../CONCEPTS.md) at the repo root, shared with compound-engineering. It defines vocabulary only (no paths, class names or numbers); concept pages go deep.

## Page format

Every page starts with YAML frontmatter:

```yaml
---
title: Match loop                      # required, unique, Title case not needed
type: system                           # required, must match the folder
summary: One line that tells a reader what they will learn here.   # required, <= 220 chars, shown in index.md
sources:                               # repo-relative files or folders this page is compiled from
  - azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Match
updated: 2026-12-21                    # required, YYYY-MM-DD of the last content change
status: current                        # current | draft | stale | superseded (decisions: proposed | accepted | deprecated | superseded)
tags: [gameplay, loop]                 # optional
---
```

`sources` is the index that ties the wiki to the code. It powers `pages-for`, the code-to-pages table in `index.md`, stale detection (a page is stale when its sources changed in git after it did), and the hooks that remind agents to update pages after code changes. List folders for system pages and specific files for narrow pages. Lint fails when a source path no longer exists.

`solutions/`, `plans/` and `brainstorms/` follow the compound-engineering schema instead (`title`, `date`, `module`, `problem_type`, `component`, `severity`, `tags`); add `summary` and `sources` when you write one by hand so it shows up well in the index and in stale checks.

Body templates per type (`python wiki/_tools/wiki.py new <type> <slug> --title ...` scaffolds them):

- **system**: Purpose · How it works · Key types and files · Contracts and invariants · Tunables · Gotchas · Related
- **concept**: Player-facing rule · Numbers · How it is implemented · Design intent · Open questions · Related
- **workflow**: When to use · Prerequisites · Steps · Verify · Troubleshooting · Related
- **decision**: Context · Decision · Consequences · Alternatives considered · Related
- **reference**: one or more tables · Related
- **source**: What it is · Key claims · Where it lands in the wiki · Contradictions with code · Related
- **query**: Question · Answer · Evidence · Follow-ups
- **solution**: Problem · Symptoms · Root cause · Solution · Prevention · Related

## Writing rules

1. **One home per fact.** State a fact on the page that owns it and link to it elsewhere. Numbers live on the concept page (player-facing) or the reference page (config tables), never in five places.
2. **Cite code by link and symbol.** Link files with relative paths (`../../azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Match/MatchController.cs`) and name symbols in backticks (`MatchController.Tick`). Avoid line numbers; they drift.
3. **Numbers carry their source.** Write a default as ``9 players (`MatchParametersCollection._players`, remote `match_players`)`` so readers know where to change it.
4. **Separate fact from inference.** Anything not verified against code or a raw source goes under *Open questions* or is marked *(unverified)*.
5. **Flag contradictions, do not smooth them over.** When code, raw sources and pages disagree, say so on the page and in the log entry.
6. **Write for a cold reader.** An agent landing on the page from `index.md` knows nothing else. Lead with the answer; keep pages under ~300 lines; split when a page serves two audiences.
7. **Link generously, with relative markdown links** (`[Match loop](../systems/match-loop.md)`). No `[[wikilinks]]`: lint cannot check them.
8. **English, plain, present tense.** Describe what the code does now; history goes to `log.md` (and a `reference/history.md` page once the game has one).

## Operations

| Operation | Trigger | Skill | Default model |
| --- | --- | --- | --- |
| Query | Any question about the game, code or workflows | `wiki-query` | haiku for lookup, sonnet for synthesis |
| Sync | You changed code, configs, generators or workflows | `wiki-sync` | sonnet |
| Ingest | A new raw source, PR, playtest, design note or external doc | `wiki-ingest` | sonnet (opus for big design docs) |
| Lint | Periodically, before releases, after big refactors | `wiki-lint` | haiku for the mechanical pass, opus for the semantic audit |
| Write | Creating or restructuring pages | `write-docs` | sonnet |
| Concept | Designing a new mechanic or feature | `concept-design` | opus |
| Compound | After solving a non-obvious problem | `ce-compound` (plugin) | per plugin |

Project subagents with the right model are in `.claude/agents/`: `wiki-scout` (haiku, read-only lookup), `wiki-writer` (sonnet, ingest and sync), `wiki-auditor` (opus, semantic lint and synthesis).

### Query

Read `index.md` first, then only the pages you need (`wiki.py search <words>` helps). Answer with links to pages and code. Verify load-bearing claims against code when a page is marked stale. If the answer took real synthesis, file it as a `queries/` page or fold it into the owning page, and log it.

### Sync (after a code change)

`wiki.py pages-for <changed paths>` lists the pages to review. Update facts, numbers, flows and invariants that changed; bump `updated`; add new files to `sources`; log `update`. The Stop hook blocks once when documented code changed without its pages.

### Ingest

Put the source in `raw/` (humans) or reference it (PRs, sessions). Write `sources/<slug>.md`, then update every affected concept/system/decision page (often 5–15), note contradictions, log `ingest`.

### Lint

`python wiki/_tools/wiki.py lint --stale` for the mechanical pass (frontmatter, broken links, missing sources, index freshness, log format, orphans, stale pages). The semantic pass (contradictions between pages, claims no longer true in code, missing pages for important systems, glossary gaps) is the `wiki-auditor`'s job. Log `lint` with what was fixed.

## index.md and log.md

`index.md` is generated from frontmatter by `wiki.py index` and regenerated automatically after every page edit. It lists every page once with its summary, grouped by type, then the code-to-pages table. Change a page's `title` or `summary` to change its index line.

`log.md` is append-only, newest at the bottom. Headings are `## [YYYY-MM-DD] <op> | <title>` with ops `bootstrap, ingest, update, query, lint, decision, concept, refactor, review`, followed by `- by:`, `- pages:`, `- sources:`, `- note:` bullets. Append with `python wiki/_tools/wiki.py log <op> "<title>" --pages ... --by "<agent> (<model>)"`. `grep "^## \[" wiki/log.md | tail -20` shows recent activity.

## Enforcement

| Check | Where | Effect |
| --- | --- | --- |
| Session briefing | `SessionStart` hook | Injects page counts, lint health and stale pages |
| Raw immutability, generated index | `PreToolUse` hook on edits | Denies edits to existing `wiki/raw/*` and to `index.md` |
| Page lint + index regen | `PostToolUse` hook on edits to wiki pages | Regenerates `index.md`; blocks with the errors if the page is broken |
| Code-to-page reminder | `PostToolUse` hook on code edits | Names the pages that document the edited file, once per page per session |
| Finish gate | `Stop` and `SubagentStop` hooks | Blocks once on lint errors, documented code changed without its pages, uncovered new code, or page edits without a log entry |
| Commit gate (opt-in) | `.githooks/pre-commit` | `secret_scan.py staged`, then `wiki.py check`; enable with `git config core.hooksPath .githooks` |
| Secret scan | `PreToolUse` hook on edits, `.githooks/secret_scan.py hook` | Denies an edit that puts a credential or a `.env`-style file inside the repo; see [Onboarding](workflows/onboarding.md#secret-scan) |
| Setup health | `python wiki/_tools/wiki.py doctor` | Verifies hooks, skills, agents, CLAUDE.md, compound-engineering config and lint |
| Machine onboarding | `python wiki/_tools/wiki.py onboard` | `doctor` plus environment (Python as `python`, git, Claude Code), agent and skill frontmatter, and a live run of every hook in a throwaway session; see [Onboarding](workflows/onboarding.md) |
