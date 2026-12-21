# Google Sheets via the API: pitfalls

From Asura Cycles (2026-07-21, the same 7 rows corrupted three times) and Piece of Peace (2026-10-01). Every rule exists because of a reproduced failure. `taxonomy.py push` applies them in one `batchUpdate` per tab (unmerge and clear under the header, write, one merge per column, dropdowns, status colour last) and then `verify` compares the full width cell by cell, plus merges, dropdowns, colours and font; PoP's first structural write (214 rows, 123 merges, 46 dropdowns) verified clean. Read this page when `push` or `verify` fails, or before any hand-rolled Sheets write.

## When to use

Any time an agent reads or writes a Google Sheet through the raw Sheets API (`spreadsheets.values.*`,
`spreadsheets.batchUpdate`) rather than a human editing it by hand — a taxonomy sheet, a config table, an
event catalog, anything with merged header cells or dropdown-validated columns. Single-cell, no-structure
edits (append one plain row, read one range) carry much less risk; the rules below matter most for bulk
writes, column reshuffles, or duplicating a sheet to create a working copy.

## Prerequisites

- An OAuth client (client ID + secret) with the Sheets API enabled in Google Cloud Console, and a
  refresh token obtained via one human-completed browser consent flow (scope
  `https://www.googleapis.com/auth/spreadsheets`). Credentials: `../.env/google-sheets.env` next to the checkout, never inside the repo.
- The target spreadsheet ID and the specific sheet/tab name.
- If the OAuth consent screen is in Cloud Console "Testing" status, refresh tokens expire in ~7 days —
  check the token's issue date before assuming it still works; redo the consent flow if it's stale.
  `python oauth_consent.py` in that same `.env` folder runs the flow: it listens on `localhost:8765`,
  prints the consent URL for a human to open, then writes the refresh token and the tab GID into
  `google-sheets.env` without printing secrets.
- When reading `google-sheets.env`, mask every key matching `SECRET|TOKEN|KEY`, not a hand-picked list —
  a mask that named the wrong key printed the client secret into a session on 2026-10-01.

## Steps

Checklist for adding one new row block (e.g. one taxonomy entry) to a sheet that uses merged header
cells and/or dropdown validation:

1. Fetch the header row (`Sheet!A1:<lastCol>1`) — confirm the *current* column order. Do not assume it
   matches what a script, a prior session, or your own memory expects (see Pitfall 2).
2. Fetch the target insertion area (or the whole sheet) — confirm current row numbers. Row numbers shift
   with every insert; never trust a row number from earlier in the same session without re-confirming.
3. `insertDimension` for the exact row count needed, `inheritFromBefore: false` unless you specifically
   want to inherit the row above's formatting.
4. `values.update` the new rows. If inserting inside an existing merged block, only touch the
   non-merged columns — the merged columns (e.g. a category/name/description header) stay owned by the
   parent row.
5. `mergeCells` for any columns that should span the new block — one `MERGE_ALL` request per column, not
   one request per column range; Sheets does not merge a multi-column block in a single call the way
   you'd expect.
6. `setDataValidation` on any enum-like property's value column, matching the *live* header order
   confirmed in step 1, not an assumed one.
7. Apply any visual marker convention this sheet uses for new/proposed rows (e.g. a background color via
   `repeatCell`), applied *after* merges are in place.
8. Re-fetch the whole affected range and verify per the Verify section below, before reporting the task
   done.

## Verify

- Fetch the **full row width**, not just the columns you think matter. `values.get` on a narrow column
  range silently drops rows that are blank in that range from the returned array, which shifts
  naive index-based verification and hides exactly the rows you most need to check.
- Check every row block's header/category columns are non-empty, and that every short-value column
  (version numbers, IDs, single words) is actually short — a long paragraph landing in a column meant for
  a short value is the signature of a column-order bug (see Pitfall 2).
- Compare a row you just wrote against a **known-good, untouched** row elsewhere in the same sheet, cell
  by cell, via a raw API fetch (`formattedValue` + `dataValidation` together). Code review of your own
  write script will not catch a systemic column-order assumption — the code is internally consistent with
  itself, just wrong relative to the live sheet.
- Confirm dropdown validation landed on the column that actually holds the value now, not the column it
  held in an earlier design. Validation does not follow a value when you rewrite a range (see Pitfall 3).

## Troubleshooting

### Pitfall 1 — `duplicateSheet` copies merges; writing into a hidden merged cell silently fails

If you duplicate a sheet and then `values.update` into a cell that is a non-top-left member of an old
merge, the write is silently dropped — no error, no warning. In the Asura incident, 19 of 28 rows lost
their header content this way on the first pass.

**Do:** after duplicating a sheet you're about to restructure, `unmergeCells` over the full range first,
*then* write values, *then* re-merge.

### Pitfall 2 — column order is not fixed across sessions

A human can drag-reorder columns in the browser with no API-visible signal that it happened. Hardcoding a
column letter mapping from memory, from an earlier session, or from a design doc — instead of fetching
the live header every time — caused a version number to land in a description column and a full
paragraph to land in a version column, twice in the same session, because the first fix re-applied the
same stale assumption instead of checking live.

**Do:** re-fetch `Sheet!A1:<lastCol>1` at the start of every session and before any bulk write.

### Pitfall 3 — data validation does not travel with `values.update`

Writing a new value into a cell that has `ONE_OF_LIST` validation does not move the validation — it stays
attached to the column, at whatever row it was set on. A genuine `insertDimension`/`deleteDimension`
moves validation correctly (Sheets tracks it structurally), but rewriting a wide range with
`values.update` to fix a column-order mistake leaves the validation sitting on the wrong column relative
to the corrected data.

**Do:** after any column-order correction, re-check validation position with an explicit per-cell query —
don't assume it followed the value.

### Pitfall 4 — `insertDimension` is trustworthy for merges and validation

Unlike the rewrite case above, a genuine `insertDimension` (inserting blank rows) correctly extends an
existing merge if the insertion point falls inside it, and correctly shifts validation on rows below by
the right offset. Verified directly in the Asura session: inserting a row inside a merged block extended
the merge range automatically. Prefer `insertDimension` over "duplicate + full rewrite" when adding one
property to an existing block.
