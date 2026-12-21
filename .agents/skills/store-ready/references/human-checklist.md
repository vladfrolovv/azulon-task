# Human checklist

Template for phase 2. Copy the open rows into `games/<game>.md` as checkboxes grouped by service (format: SKILL.md game page template, example: `games/vampire-cats.md`), replace `<...>` with real values. Company rows are done once; check `company/accounts.md` first.

## Company (once)

| # | Do | Where | Give back | Blocks |
| --- | --- | --- | --- | --- |
| C1 | Developer account; note personal vs organization | play.google.com/console | account type, developer name | release |
| C2 | Apple Developer Program (organization needs D-U-N-S) | developer.apple.com | Team ID | iOS |
| C3 | Paid Apps agreement, tax, banking | App Store Connect → Business | done | iOS IAP |
| C4 | Payments profile (merchant) | Play Console → Settings → Payments profile | done | Android IAP |
| C5 | AdMob account, link to Play and App Store accounts | admob.google.com | publisher id `pub-…` | ads |
| C6 | Domain + site with privacy policy, terms, `app-ads.txt` (agent drafts the texts) | registrar / hosting | URLs | store listing, real ads |
| C7 | Support email | domain mail | address | store listing |
| C8 | Password manager vault for keys | 1Password / Bitwarden | name of the vault | build |
| C9 | Firebase / Google Cloud organization, Amplitude organization | console.firebase.google.com, amplitude.com | org names | analytics |

## Per game

| # | Do | Where | Give back | Blocks |
| --- | --- | --- | --- | --- |
| G1 | Release keystore: run the command the agent gives (`keytool …`), store `.keystore` and both passwords in the password manager, set env vars `<GAME>_KEYSTORE`, `<GAME>_KEYSTORE_PASS`, `<GAME>_KEY_ALIAS`, `<GAME>_KEY_PASS` on the build machine | local + password manager | "done", never the passwords | AAB |
| G2 | Create the app `<Title>`, package `<package>`, game, free; turn on Play App Signing | Play Console → Create app | Play Console link | everything Android |
| G3 | Upload the first AAB (agent builds it) to Internal testing; add yourself as tester | Play Console → Testing → Internal | done | G4 |
| G4 | Create in-app products: `<id>` `<consumable/non-consumable>` `<price>` … (needs the AAB from G3) | Play Console → Monetize → Products → In-app products | done | IAP |
| G5 | License testers (Gmail list) so test purchases are free | Play Console → Settings → License testing | done | IAP test |
| G6 | Closed test track with ≥ 12 testers for 14 days (personal accounts only) | Play Console → Testing → Closed | start date | production |
| G7 | App content: every form answered by the agent from skill `google-play` (app-content.md) | Play Console → Policy → App content | done | review |
| G8 | Store listing: title, short and full description, icon 512, feature graphic 1024×500, phone screenshots (agent prepares drafts) | Play Console → Grow → Store listing | approve drafts | review |
| G9 | Bundle id `<bundle>` + app record; same IAP products | developer.apple.com → Identifiers; App Store Connect | Apple app id | iOS |
| G10 | AdMob apps (Android, iOS) and ad units: one rewarded + one interstitial per platform (placements are split in our analytics, not in AdMob) | AdMob → Apps → Add app → Ad units | app ids `ca-app-pub-…~…`, unit ids `ca-app-pub-…/…` | real ads |
| G11 | Consent messages: GDPR (EEA, UK, CH), US states, IDFA explainer (iOS); publish | AdMob → Privacy & messaging | done | release |
| G12 | Link AdMob app to the store listing once live | AdMob → App settings | done | real ads |
| G13 | Firebase project `<game>`: add Android `<package>` and iOS `<bundle>` apps; enable Crashlytics | console.firebase.google.com | `google-services.json`, `GoogleService-Info.plist` dropped into `<path>` | analytics, crashes |
| G14 | Amplitude projects `<Game> Dev` and `<Game> Prod` | amplitude.com → Projects | both API keys (public, fine in chat) | analytics |
| G15 | Play Games Services (only with sign-in): create the Games project, OAuth consent screen, Android credential with `<package>` and the SHA-1 of the app signing key **and** the upload key, testers, publish ([accounts.md](accounts.md)) | Play Console → Grow → Play Games Services → Setup and management | numeric Games app id | sign-in |

## Rules for the agent

- Post only open rows, with real values substituted; put `Blocks` so the user knows the order.
- Files from the user go to the path named in the row; never ask for passwords, signing keys or service-account JSON in chat.
- Strike a row in `games/<game>.md` the moment it is done.
