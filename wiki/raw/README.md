# Raw sources

Immutable inputs to the wiki: game-design documents (the GDD), meeting and playtest notes, reference articles, exported chats, screenshots. Humans add files here; agents only read them.

- Add a new file instead of editing an existing one (a hook blocks edits to existing raw files). Date-prefix notes: `2026-10-02-playtest-notes.md`.
- Prefer markdown or plain text. PDFs and images are fine; agents summarise them into `wiki/sources/`.
- After adding a source, ask an agent to ingest it (skill `wiki-ingest`). It writes `wiki/sources/<slug>.md`, updates the affected pages and logs the ingest.

The code in `azulon-task-unity/` is also a raw source; the wiki links to it instead of copying it.
