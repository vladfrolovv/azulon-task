---
name: store-ready
description: Turn an Ignorant Games Unity prototype into a store-ready mobile product - consent (GDPR/UMP, ATT), analytics (Firebase, Amplitude), crash reporting (Crashlytics), ads (AdMob rewarded and interstitial), in-app purchases (Unity IAP 5), release signing and AAB, store listing and data safety. Use whenever the user wants to ship, publish, release or monetize a game, add ads, purchases, analytics, GDPR or consent, prepare a store build, or says "store ready", "в стор", "підключи рекламу/покупки/аналітику". Piece of Peace is the reference implementation.
---

# Store ready

Vault: [IGNORANT-Games/ignorant-games-vault](https://github.com/IGNORANT-Games/ignorant-games-vault) (company accounts, legal, one page per game; local path per machine). Reference game: Piece of Peace ([IGNORANT-Games/piece-of-peace](https://github.com/IGNORANT-Games/piece-of-peace), wiki pages `wiki/systems/{consent,ads,purchases,analytics}.md`).

## Phases

Run them in order. Phase 2 goes out before any code, because accounts, store review and the Play closed test take days.

### 1. Audit

Read the game's CLAUDE.md, `games/<game>.md` in the vault (create it from the template below if missing), `company/accounts.md`. Collect:

- package / bundle id, Unity version, platforms, DI and architecture conventions of the repo;
- where progress and currency live, what the save is, where a reward or a purchase would land;
- natural ad moments (death, retry, level end, double reward) and things worth selling (no ads, currency, starter);
- what is already integrated.

Agree the monetization design with the user in one message: placements, products with ids and prices, ad frequency caps. Ids: `ignorantgames.<game-code>.<item>`, the same id in both stores.

### 2. Human checklist

Fill [human-checklist.md](references/human-checklist.md) for this game: only tasks still open, with real ids, names and file paths. Post it in chat as a table and write it into `games/<game>.md` (section **Human tasks**) as checkboxes grouped by service (Company, Google Play, Ads, Analytics, Apple), one `- [ ] **N. Title** what` line plus an indented `where → give back` line each. Open with the order line (which tasks block which). Never ask for secrets in chat: keystore and passwords go to the password manager, the build reads them from environment variables.

Re-post the open tasks whenever the user returns something; tick done ones (`- [x]`) in the vault and update the `done/total` count in the vault `README.md` games table.

### 3. Integrate

One module at a time, each behind an interface with an Editor simulation, so the game runs and tests pass with no SDK keys:

| Order | Module | Reference |
| --- | --- | --- |
| 1 | Consent: UMP, ATT, boot gate, Settings privacy button | [consent.md](references/consent.md) |
| 2 | Analytics: sinks, trackers, taxonomy | [analytics.md](references/analytics.md) |
| 3 | Crash reporting | [crashes.md](references/crashes.md) |
| 4 | Ads: rewarded, interstitial, caps, no-ads entitlement | [ads.md](references/ads.md) |
| 5 | Purchases: store, ledger, restore, prices | [iap.md](references/iap.md) |
| 6 | Release build: keystore, AAB, versioning, iOS | [build.md](references/build.md) |
| 7 | Store listing, data safety, rating | Creative Fabric `aso` / `store-page` for texts and graphics (vault `guides/launch.md`), skill `google-play` ([SKILL.md](../google-play/SKILL.md)) for Console forms |
| opt. | Accounts: Google Play Games sign-in (before cloud save, leaderboards) | [accounts.md](references/accounts.md) |

Follow the game repo's own conventions (CLAUDE.md, its Unity skill). Game code never references an SDK: only adapters (`UnityStore`, `AdMobAdsNetwork`, sinks) do. Keys and ids live in a config asset, never in code. Test ad unit ids in Editor and development builds.

A missing key is not a blocker: the adapter logs one warning and does nothing. Keep integrating; the row stays open in the checklist.

### 4. Verify

- EditMode tests for every controller with fake store / network / sinks (grant once, confirm, caps, consent gating).
- Editor play: simulated ads and store, consent sheet in the debug geography EEA.
- Device: test ads show, UMP form appears with EEA debug geography, a license-tester purchase goes through and is not granted twice after reinstall, Firebase DebugView and Amplitude see events, a forced test crash reaches Crashlytics.

### 5. Write back

- `games/<game>.md`: ids, versions, status, human task checkboxes.
- Module references: new gotchas, version bumps. The next game must not hit the same wall.
- `README.md`: the game's row (status, `done/total` human tasks) and links to new pages only.

## Game page template

```markdown
# <Game>

| | |
| --- | --- |
| Repo | `<path>` |
| Package / bundle | `com.ignorantgames.<game>` |
| Unity | <version> |
| Play Console | <link or ?> |
| App Store Connect | <link or ?> |
| AdMob app ids | Android `?` · iOS `?` |
| Ad units | <placement> Android `?` iOS `?` |
| IAP | <id> <type> <price> |
| Firebase project | `?` |
| Amplitude | dev `?` · prod `?` |
| Status | prototype / integrating / closed test / live |

## Human tasks

Order: <which tasks block which>. Passwords and keystores never go to chat.

### Google Play

- [ ] **1. <Title>** <what to do, with real ids and prices>.
  <where> → give back: <what>
```
