---
title: Onboarding a machine for agents and the repo
type: workflow
summary: "Set up a new machine so Claude Code agents work with the wiki: install, clone, run `wiki.py onboard`, fix what it reports, then confirm in a first Claude Code session."
sources:
  - wiki/_tools/wiki.py
  - .claude/settings.json
  - .claude/agents
  - .claude/skills
  - .githooks/pre-commit
  - .githooks/secret_scan.py
  - .compound-engineering/config.yaml
  - wiki/.obsidian
updated: 2026-12-21
status: current
tags: [onboarding, setup, agents, hooks, workflow]
---

# Onboarding a machine for agents and the repo

**Clone, run `python wiki/_tools/wiki.py onboard`, fix every FAIL, open Claude Code in the repo root and check the first reply mentions the wiki briefing.** The command checks the environment, the repo setup and the live behaviour of every hook, and prints the fix for each problem.

## When to use

- A new machine, a new team member, a fresh clone, or a new cloud environment.
- Hooks seem silent (no "Project knowledge base" briefing at session start, no reminder after a code edit).
- After changing `.claude/settings.json`, an agent, a skill or `wiki.py`.

## Prerequisites

| Need | Why | Get it |
| --- | --- | --- |
| git | clone, staleness detection | git-scm.com |
| Python 3.8+, callable as `python` | every hook runs `python wiki/_tools/wiki.py hook ...`; standard library only | Windows: python.org installer with "Add to PATH" or `winget install Python.Python.3.12`. macOS/Linux: if only `python3` exists, `ln -s "$(which python3)" /usr/local/bin/python` |
| Claude Code | runs the agents; reads `CLAUDE.md`, `.claude/settings.json`, `.claude/agents`, `.claude/skills` from the repo; vault skills linked into `~/.claude/skills` also count | CLI (`npm install -g @anthropic-ai/claude-code`), desktop app or IDE extension |
| Unity (version in `azulon-task-unity/ProjectSettings/ProjectVersion.txt`) | only for game work (generator, tests, playtests); not needed for the wiki | Unity Hub |
| compound-engineering plugin *(optional)* | `ce-compound`, `ce-plan`, `ce-brainstorm` write into `wiki/` | Claude Code `/plugin` marketplace; installed per user, the repo already has `.compound-engineering/config.yaml`. The project `.claude/settings.json` disables the superpowers and github plugins to save tokens per session |
| Trello connector with write tools *(optional)* | skill `trello` reads and edits the game's board (vault `games/<game>.md` → Board) | claude.ai → Settings → Connectors → Trello, enable the `trelloWrite*` tools |
| Obsidian *(optional)* | browse the wiki as a graph | obsidian.md |

Without `python` on the PATH the hooks fail open: nothing breaks, and nothing is checked either. This is the most common silent failure.

## Steps

1. **Clone and check out the working branch.**
2. **Run the check:** `python wiki/_tools/wiki.py onboard`. Add `--enable-commit-hook` to also turn on the pre-commit hook (`git config core.hooksPath .githooks`), which runs the secret scan and then the wiki check. Turn it on: it is the only gate that stops a credential committed from a shell or another tool.
3. **Fix every `FAIL`.** Each line prints its fix. `warn` lines are optional tools.
4. **Open Claude Code in the repo root** (not in `azulon-task-unity/`). When asked, trust the project and allow its hooks. Personal overrides go in `.claude/settings.local.json`, which git ignores.
5. **Confirm in a first session:** ask "what does the wiki say about respawn?". The session should start with a "Project knowledge base" briefing, and the answer should come from `wiki/` pages with links.
6. **Optional: Obsidian.** *Open folder as vault* on `wiki/`. The shared config in `wiki/.obsidian/` is committed; your workspace, plugins and themes stay local.

## Verify

`onboard` prints four groups and ends with `READY` or `NOT READY`:

| Group | What it checks |
| --- | --- |
| Environment | Python version, `python` on PATH, git, inside the repo, Claude Code CLI (warn only), Unity version needed |
| Repository setup | everything `doctor` checks (hooks wired on all five events, the six skills, the three agents, the `CLAUDE.md` contract, `docs_root: wiki`, wiki lint), plus agent and skill frontmatter and the Obsidian ignore rules |
| Hook behaviour | runs each hook with a throwaway session: the briefing is injected; edits to `index.md` and existing `raw/` files are denied; ordinary edits are allowed; a code edit names its pages; Stop lets a clean session finish and blocks one with unsynced code; SubagentStop runs. The throwaway state is deleted afterwards |
| Optional | pre-commit hook (secret scan and wiki check), compound-engineering plugin, Obsidian vault config |

Exit code 0 means ready, 1 means at least one `FAIL`. `python wiki/_tools/wiki.py doctor` is the quicker check of the repo setup alone.

## Secret scan

`.githooks/secret_scan.py` keeps credentials out of the repo. Real secrets live in `../.env/` next to the checkout, never inside it.

| Mode | Runs | Effect |
| --- | --- | --- |
| `staged` | `.githooks/pre-commit`, before the wiki check | Scans added lines and file names in the index; exit 1 stops the commit |
| `hook` | `PreToolUse` on `Edit\|Write\|MultiEdit\|NotebookEdit` in `.claude/settings.json` | Scans the new text of an edit to a file inside the repo; exit 2 denies the edit. Paths outside the repo are not checked |
| `tracked` | by hand: `python .githooks/secret_scan.py tracked` | Audits every tracked text file up to 8 MB |

It matches three things: known key shapes (Google API key, OAuth client secret, refresh and access tokens, private key blocks, service account JSON, `wrc_live_`, GitHub, Slack, AWS, `sk-`, Trello), the exact values of every `SECRET|TOKEN|KEY|PASSWORD` entry in `../.env/*.env` that is 16 characters or longer, and blocked file names (`.env`, `*.env`, `*credentials*.json`, `*client_secret*.json`, `service-account*.json`, `*.pem`, `*.p12`, `*.pfx`, `*.keystore`, `*.jks`; `.env.example` is allowed). Firebase client configs (`google-services.json`, `google-services.xml`, `google-services-desktop.json`, `GoogleService-Info.plist`, listed in `FIREBASE_CONFIGS`) are exempt from the Google API key rule only: that key is a public client identifier, and the team keeps these files in the repo. Findings print file, line and rule, never the value. A new key format means a new entry in `RULES`.

The scan does not see shell commands that write files, and `git commit --no-verify` skips it. Run `tracked` once after scaffolding a repo with history: a committed key needs rotating, not only deleting.

## Troubleshooting

- **No briefing at session start**: Claude Code was opened outside the repo root, the project hooks were not trusted, or `python` does not resolve. Rerun `onboard`.
- **`python` opens the Microsoft Store (Windows)**: disable the "App execution aliases" for python in Windows settings, then install Python properly.
- **Hooks time out**: the Stop hook has 60 s; a very slow disk or antivirus scan of `%TEMP%` can exceed it. Hook state lives in the system temp folder under `claude-wiki-hooks/`.
- **Stale warnings right after cloning**: normal when code changed after its pages in history; see [the staleness rules](../SCHEMA.md#enforcement) and run the `wiki-sync` skill if a page is really behind.
- **Lint errors on a fresh clone**: someone pushed a broken page; `python wiki/_tools/wiki.py lint` names it. Enabling the pre-commit hook prevents this.

## Related

- [SCHEMA.md](../SCHEMA.md): how the wiki is organised and enforced
- [Overview](../overview.md)
- Vault: [template README](https://github.com/IGNORANT-Games/ignorant-games-vault/blob/main/templates/game-repo/README.md), [tools map](https://github.com/IGNORANT-Games/ignorant-games-vault/blob/main/company/tools.md)
