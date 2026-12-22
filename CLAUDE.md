# CLAUDE.md

Guidance for every agent working in this repository (Claude Code reads this file; Codex reads `AGENTS.md`, generated from it by the vault's `scripts/skills.py sync`, so edit this file only).

## Company vault

Skills, templates and per-game values live in the Ignorant Games vault ([IGNORANT-Games/ignorant-games-vault](https://github.com/IGNORANT-Games/ignorant-games-vault)). This game's page: `games/azulon-task.md` (ids, art pipeline, board, sound, human tasks). Change a skill in the vault, not in this repo's copy; `scripts/skills.py check` reports drift.

## Knowledge base: read first, write after

`wiki/` is the shared memory of every human and agent working here: an LLM-maintained wiki (Karpathy's LLM Wiki pattern) whose conventions live in `wiki/SCHEMA.md`. This applies to the main session and to every subagent. How systems work lives there, not here.

- **Before non-trivial work** read `wiki/index.md`, then the pages for the area you touch. `python wiki/_tools/wiki.py pages-for <path>` maps code to pages; `python wiki/_tools/wiki.py search <words>` finds pages; `CONCEPTS.md` is the glossary. Prefer the wiki to re-reading code; open the code to verify when a page is flagged stale or a detail is load-bearing.
- **After changing behaviour, contracts, tunables, generators or workflows** update the covering pages in the same change (skill `wiki-sync`), then log it: `python wiki/_tools/wiki.py log update "<what changed>" --pages <pages> --by "<agent> (<model>)"`. A new system gets a new page (skill `write-docs`). A non-obvious fix becomes a `wiki/solutions/` page (`ce-compound`). An answer that took real digging goes to `wiki/queries/` (skill `wiki-query`).
- **Every subagent you spawn** gets this line in its prompt: "Read wiki/index.md and the wiki pages for your area first; if you change behaviour, update those pages and append wiki/log.md." The `Stop` and `SubagentStop` hooks check it.
- **Code beats the wiki.** When they disagree, fix the page and say so in the log. Never edit `wiki/raw/*` (immutable sources) or `wiki/index.md` (generated).
- **Pick the cheapest model that does the job** ([orchestration](https://github.com/IGNORANT-Games/ignorant-games-vault/blob/main/specs/2026-10-23-agent-orchestration.md)): `wiki-scout` (haiku) for lookups and mechanical checks, `wiki-writer` (sonnet) for writing and syncing pages (one per sync, scoped to the diff), `wiki-auditor` (opus) only for audits, synthesis, decisions and concept design. Raster art goes to Codex (skill `codex-delegate`).
- `python wiki/_tools/wiki.py doctor` checks the repo setup; `python wiki/_tools/wiki.py onboard` checks a whole machine including live hook behaviour (`wiki/workflows/onboarding.md`).

## Replies and token economy

- Final replies are at most 5 lines of results, plus open questions. No recaps of work the user watched, no restating what hooks or tools already printed.
- No narration before tool calls. One short line only when a step takes more than a minute.
- Batch independent tool calls into one message; chain shell steps into one command.
- Ask tools for the narrowest data: one Trello list or card rather than a whole board, `grep`/`sed -n` ranges rather than whole files, `head`/`tail` on logs.
- Load a skill only when the task clearly matches it.
- Subagent prompts ask for replies of at most 10 lines. Do small edits and lookups yourself when you already have the context.
- Answer in the user's language; code, wiki and commits stay in English.

## Project

- Unity **6000.4.5f1** project in `azulon-task-unity/`. Render pipeline: URP 17.4.0. Input: Input System 1.19.0. UI framework: uGUI 2.0.0 with TextMeshPro.
- Third-party code: none (task rule: no third-party frameworks). Art: Kenney CC0 kits in `Assets/AzulonTask/Art/Kenney`.
- Flow (scenes, boot): one game scene; `GameController` creates `GameModel`. Details: `wiki/systems/architecture.md`.

## Layout

- `azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/Models/<Feature>` → namespace `AzulonTask.<Feature>` (assembly `AzulonTask.Models`, no scene objects).
- `azulon-task-unity/Assets/AzulonTask/Scripts/Runtime/{Controllers,Views}/<Feature>` → namespace `AzulonTask.<Feature>` (assembly `AzulonTask.Presentation`).
- Tests: `Assets/AzulonTask/Tests/EditMode`. Data: `Assets/AzulonTask/Content`.

## Hard rules

- Models never reference views, controllers or scene objects ([architecture](wiki/systems/architecture.md)).
- Views change game state only through `GameModel` ([architecture](wiki/systems/architecture.md)).
- Class names end in `Model`, `View` or `Controller` by role, and code has no comments ([architecture](wiki/systems/architecture.md)).
- New items and behaviours are data plus one `ItemRule` subclass, never edits to core systems ([van packing](wiki/concepts/van-packing.md)).

## Secrets

Never in the repo: secrets live in `../.env/` next to the checkout or in the password manager. `.githooks/secret_scan.py` blocks edits and commits that carry them (`git config core.hooksPath .githooks`).
