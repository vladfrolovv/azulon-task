---
name: analytics-taxonomy
description: Use when designing, adding, changing, reviewing or implementing analytics events in an Ignorant Games Unity game, when asked about the event taxonomy, funnels (FTUE, retention), match, economy or monetization metrics, when starting analytics in a new game, or before touching analytics/taxonomy.json, the taxonomy Google Sheet or any Google Sheet through the Sheets API.
---

# Analytics taxonomy

One source of truth per game, `analytics/taxonomy.json`, and one tool, [scripts/taxonomy.py](scripts/taxonomy.py) (stdlib; `openpyxl` only for `xlsx`). The Google Sheet (tabs `Events` and `User_Prop`, the Asura Cycles layout) is a mirror people review: never write it with hand-rolled API calls. Updating the sheet is publishing: do it when the user asked for the sheet to change, not as a side effect.

Per-game values (spec path, sheet name, credentials keys, contexts, code folder, local log path): `games/<game>.md` → **Analytics**. Vendor SDKs (Firebase, Amplitude) and consent: [store-ready analytics](../store-ready/references/analytics.md). Worked example: Piece of Peace, 53 events.

## Start analytics in a new game

1. Copy [references/starter-taxonomy.json](references/starter-taxonomy.json) to `analytics/taxonomy.json`: 23 `proposed` events every game needs (launch, boot, pause, scene loads, connectivity, remote config, currency, screens, settings, tutorial, rewarded ads, store) and 7 user properties, descriptions in Ukrainian. Delete what the game will not send.
2. Fill `settings`:

   | Key | Meaning | PoP |
   | --- | --- | --- |
   | `code_dir` | folder of the analytics code: generated constants go here, `Track` calls are checked here; empty = skip code checks | `piece-of-peace-unity/Assets/PieceOfPeace/Scripts/Runtime/Analytics` |
   | `namespace` | C# namespace of the generated constants | `PieceOfPeace.Analytics` |
   | `wiki_page` | page with the `<!-- events:start -->` … `<!-- events:end -->` block | `wiki/reference/analytics-events.md` |
   | `env_file` | credentials file, relative to the repo root; env var `SHEETS_ENV` overrides | `../.env/google-sheets.env` |
   | `sheet_id_key`, `sheet_gid_key` | keys in that file holding the spreadsheet id and the `Events` tab gid | `TAXONOMY_SHEET_ID`, `TAXONOMY_SHEET_GID` |
   | `track_kinds` | category → suffix of its Track method (`TrackMatch`) | `{"match": "Match", "meta": "Meta"}` |
   | `context_blocks` | C# `Add<Name>(...)` method → category whose context it fills | `{"MatchContext": "match", "MetaContext": "meta"}` |
   | `xlsx` | default `xlsx` output | `analytics/taxonomy.xlsx` |

3. Add the context categories the game needs (`contexts.<category>`: properties every event of that category carries; PoP `match` and `meta`).
4. Create the wiki page with the empty block, then `taxonomy.py wiki`, `code`, `validate`.
5. Sheet: create it from the Asura layout, put its id and gid in the credentials file, `push`.

## Commands

Run from anywhere in the game repo: `python <skill>/scripts/taxonomy.py <command>` (repo copy: `.claude/skills/analytics-taxonomy/scripts/taxonomy.py`). `--spec <path>` first points at another spec.

| Command | Does |
| --- | --- |
| `validate` | Lints the spec (naming, types, enums, SDK limits), checks the wiki catalogue and generated constants are fresh, checks every `Track` call against the spec. No network |
| `wiki` | Regenerates the catalogue block on the wiki page |
| `code` | Regenerates `AnalyticsEvents.cs`, `AnalyticsParams.cs`, `AnalyticsUserProps.cs` (name constants) |
| `push` | Rebuilds both tabs from the spec (unmerge, clear, write, merge, dropdowns, status colours, reference fonts and widths), keeps the `QA` column, then verifies |
| `verify` | Fetches the live sheet and compares every cell, merge, dropdown and status colour with the spec |
| `xlsx [path]` | Both tabs to an Excel workbook in the sheet layout. No network |
| `pull` | Prints the live `Events` tab as events with their own properties, to import edits people made in the sheet |

PoP also has `analytics/report.py` (funnel, places, score split, economy from local `events.jsonl`): game-specific, copy and adapt it per game.

Credentials (`GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET`, `GOOGLE_REFRESH_TOKEN`, the sheet keys) live in the credentials file outside the repo. `the refresh token has expired` means a human runs `python oauth_consent.py` in that folder (about once a week while the consent screen is in Testing). Never print values from that file; mask every key matching `SECRET|TOKEN|KEY`.

## Changing the taxonomy

1. `verify` first. Differences mean someone edited the sheet: `pull`, read the diff against the spec, merge what is intended into `taxonomy.json`. A `push` overwrites every managed column.
2. Edit `analytics/taxonomy.json`.
3. `code`, `wiki`, `validate`, then `push`. Done means `verify: OK`.
4. Update the hand-written parts of the wiki page if a rule, a covered question or a code prerequisite changed, then log it ([wiki-sync](../wiki-sync/SKILL.md)).

## Designing an event

Start from the question: know what the event lets us decide before adding it. If nobody would act on the answer, do not add the event or the property. The decision each event group serves lives in the game's measurement plan (PoP `wiki/plans/2026-10-02-analytics-measurement-plan.md`).

- **Spec shape**: `contexts.<category>` (every event of that category), `events[].properties` (the event's own), `user_properties`. In the sheet every event lists its context, then its own rows.
- **No technical fields**: whatever an SDK attaches by itself (event time, app version, platform, device, language, country, user id, session id and number, event id, install and last-seen time, days since install) is neither an event property nor a user property. A user property describes the player, not the session or the device.
- **Names**: events and event properties `camelCase` (`chestOpened`, `matchId`); user properties `snake_case` (`coins_balance`); enum values are the C# enum member (`Vomit`, `LeaveMatch`) because the code sends `ToString()`.
- **Category decides the context**; never repeat a context property as an own one. If every event of a category needs a value, add it to the context.
- **Budget**: at most 25 parameters per event including the context, at most 25 user properties (Firebase limits). Names ≤ 40, user property names ≤ 24.
- **One home per fact**: no property that is constant, derivable from another property of the same event or its context, or always a fixed number. A second id for the same thing (`itemId` next to `itemIndex`) is a repeat.
- **Units in names**: durations end with `S` or `Ms` (`loadDurationMs`); lifetime counters start with `total` in events and end with `_total` in user properties; booleans start with `is`, `was`, `has` or `can`.
- **Descriptions in Ukrainian** (the team reads the sheet), in player terms, saying only what happened and when it is sent: event ≤ 120 characters, property ≤ 100. No class names, no reasons (those live in the measurement plan).
- **Context values are after the action**: `coins` on `chestOpened` is the balance after paying.
- **Volume**: nothing per frame or per hit. Per-action events are fine (tens per match); continuous things are aggregated on a summary event at the end.
- **Privacy**: no nickname text, no free user text, no device ids.
- **`since`**: the app version that first sends it. **`status`**: `proposed` (no code, orange rows), `implemented` (a `Track` call exists and `validate` passes), `live` (seen in the SDK debug view; a human decides), `deprecated` instead of deleting an event that ever shipped.
- **A user property** needs `when` (the moment it is set) and is set in code at exactly that moment.

## Reviewing the taxonomy

`validate` catches case, limits, description length, unit suffixes and code drift. Review event by event for what it cannot check:

1. **Name**: object plus past participle (`chestOpened`, `opponentKilled`), from the player's side, no internal jargon or class names. The same thing has the same name everywhere (`itemSlot`, `itemId`, `trigger`, `screen`).
2. **Category** matches the context the event needs; an event that needs a match value outside `match` carries `matchId` as an own property.
3. **Every property earns its row**: drop constants, derivable values, second ids, technical SDK fields.
4. **User properties** describe the player's current state and have a real `when`.
5. **Description** says what happened and when; check it against the code that sends the event.
6. A rename or removal goes through the code too: spec, `code`, trackers, tests, reports, measurement plan, then `validate` and the EditMode run.

## Reading the sheet

`Events`: `QA` (the human reviewer's mark; never write it), `Event Category`, `Event Name`, `Event Description` (merged over the event's rows), `Event Property`, `Property Type`, `Sample Values` (dropdown on enums), `Property Description`, `Start Ver.`. `User_Prop`: `QA`, `User Property`, `Property Value` (type), `Sample Values`, `When to change`, `Property Description`. Orange rows are proposed, white are in the build, grey are deprecated. Any other Sheets API work: [references/sheets-pitfalls.md](references/sheets-pitfalls.md) first.

## Implementing events in code (house pattern)

1. Add the event to the spec, run `code`, use `AnalyticsEvents.X` / `AnalyticsParams.Y`. No string literals for names.
2. Game controllers never reference the analytics namespace. Expose what happened as an observable on the owning controller (a `Subject` with a small readonly struct) and subscribe in the tracker of that scope (PoP: `SessionAnalyticsController`, `EconomyAnalyticsController` in ProjectContext, `MenuAnalyticsController`, `MatchAnalyticsController`). Views call controller methods, never analytics.
3. Write the call in this literal shape, one own property per line, so `validate` can check it: `Track<Kind>(AnalyticsEvents.X, new AnalyticsPayload { { AnalyticsParams.Y, value }, ... });` with the kind from `track_kinds`, plain `Track(...)` for categories without a context. Never put a context property in the payload (context goes in the `Add<Context>` methods named in `context_blocks`). Enum values go through `AnalyticsPayload.Name`. User properties: `SetUserProperty(AnalyticsUserProps.X, value)`.
4. No new tickables: derive durations from reactive properties and the match clock, aggregate per match, send in-match events only for rare things.
5. Set `status` to `implemented`, run `validate` (it fails when code and spec differ), add or extend a test that ends with a taxonomy assertion (PoP `AnalyticsTests.AssertMatchesTaxonomy`).
6. Verify like any code change: compile or the EditMode run, then a capture run when a binding changed (EditMode tests do not exercise the installers).

Sending to a vendor is one class: an `IAnalyticsSink` bound in the project installer (Firebase and Amplitude on devices, JSONL in the Editor and dev builds).

## Answering questions with data

State the metric as events and properties from the spec (`D1 = players with gameLaunched on day 1 / players with gameLaunched.isFirstLaunch on day 0`). Live data: the Amplitude MCP with the project ids from the game page. Local data: the game's report script on `events.jsonl` (path on the game page). Say how many matches and sessions an answer rests on; tens of matches show a broken funnel, not a 5% difference. If the spec cannot answer the question, say which event or property is missing and propose it; never invent a name that is not in `taxonomy.json`.
