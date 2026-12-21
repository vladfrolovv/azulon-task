# Play Console forms

**Main reference for registering an app in Play Console** (skill `google-play`, section *Registering an app*): walk sections 0–12 in order for every new app. Creative Fabric turns these sections into a step-by-step page (`mt store console init <slug>`, `mt ui` → Store → Play Console); `## N. Title` headings, `Where:` lines, tables and fenced blocks are its input, so keep that shape. Write answers in the Console's own option wording (at least its first words, e.g. `No`, `Game`, `All functionality in my app …`, `☑ 13-15 · ☑ 16-17`): CF marks the matching Console option and shows anything it cannot match as a note.

Policy and programs → App content, plus store settings. Filled for our default stack (AdMob + UMP, Firebase Analytics + Crashlytics, Amplitude, Unity IAP, optional Play Games sign-in, target 13+). **Delta** column says when a game must answer differently. Answers describe the release build, including features the user confirms will ship in it.

## 0. Create app

Where: All apps → Create app

| Field | Answer | Delta |
| --- | --- | --- |
| App name | the store title (≤ 30 chars, from the listing) | |
| Default language | English (United States) – en-US | |
| App or game | Game | |
| Free or paid | Free | paid app → Paid (cannot switch back to free later) |
| Developer Program Policies | ☑ | |
| US export laws | ☑ | |

Package name is fixed by the first AAB upload (section 12), not here; it can never change afterwards.

## 1. Privacy policy

Where: Policy and programs → App content → Privacy policy

| Field | Answer |
| --- | --- |
| Privacy policy URL | the game's page on the company domain (`company/privacy-policy.md` draft), `?` until it is live |

## 2. App access

Where: Policy and programs → App content → App access

| Field | Answer | Delta |
| --- | --- | --- |
| Access | All functionality in my app is available without any access restrictions | login-gated content, server accounts → give test credentials |

## 3. Ads

Where: Policy and programs → App content → Ads

| Field | Answer | Delta |
| --- | --- | --- |
| Does your app contain ads? | Yes | no ads SDK → No |

## 4. Advertising ID

Where: Policy and programs → App content → Advertising ID

| Field | Answer | Delta |
| --- | --- | --- |
| Does your app use advertising ID? | Yes | no AdMob and no Firebase Analytics → No |
| Purposes | Advertising or marketing, Analytics | |

## 5. Content rating (IARC)

Where: Policy and programs → App content → Content rating

Email: support email. Category: **Game**.

### Violence, blood or gory images

| Question | Answer | Delta |
| --- | --- | --- |
| Contains violence, blood or gory images? | Yes if anything hits, bites, shoots or kills; else No | |
| Select all that apply | ☑ against humans (humanoid enemies) · ☑ against non-humans (animals, monsters, the player creature) · ☐ disturbing images · ☐ blood not related to violence | tick only what exists |

Per ticked group (humans / non-humans):

| Question | Answer | Delta |
| --- | --- | --- |
| Setting | Fantastical | real-world realistic → Realistic |
| Pixelated or childlike style | Yes, child-like (cute, chunky, cartoon) | pixel art → pixelated; realistic → No |
| Reactions to violence | Unrealistic | ragdolls, pain → Realistic |
| How presented | Often depicted from a distant perspective (top-down / far camera, core loop) | rare → Rarely; close camera → close-up |
| Blood / gore level | Mild/Limited if blood is shown or used as currency near violence; None otherwise | |
| Realistic or historical war setting (humans) | No | |
| Innocent / defenceless characters seriously injured or killed (humans) | No (enemies are armed / aggressive) | civilians can be hurt → Yes, with/without penalties |
| Creatures behave or respond like humans (non-humans) | Yes if a humanoid form or the player is hit; else No | |
| Violence against real-world animals (non-humans) | Yes if dogs, cats, birds etc. can be hurt | |
| Fierce sounds, sinister characters, dark overtones | No for cute style | horror tone → Yes |

### Other sections

| Section / question | Answer | Delta |
| --- | --- | --- |
| Fear: scary, horrifying or disturbing pictures or sounds | No (cosy-spooky is not fear) | jump scares, horror → Yes + Rare/Often |
| Sexuality | No | |
| Language (profanity, crude) | No | |
| Controlled substances (drugs, alcohol, tobacco) | No | |
| Crude humour | No | toilet jokes → Yes |
| Gambling: real money | No | |
| Gambling: simulated (casino, slots) | No | loot boxes with paid currency → check Play loot-box rules |
| Users can interact or exchange content | No | chat, multiplayer, UGC → Yes |
| Shares user's location with other users | No | |
| Users can purchase digital goods | Yes | no IAP → No |
| Unrestricted internet / web browser | No | |
| News or educational product | No | |

Expected result: PEGI 7 / ESRB E10+ (Fantasy Violence, In-Game Purchases).

## 6. Target audience and content

Where: Policy and programs → App content → Target audience and content

| Field | Answer | Delta |
| --- | --- | --- |
| Target age groups | ☑ 13-15 · ☑ 16-17 · ☑ 18 and over | never tick under 13: Families policy bans our analytics and personalised ads |
| Appeal to children | Yes, unintentionally (cute style) → explanation below | realistic / mature style → No |
| Store presence: show to children | No | |

Explanation text:

```
<Game> is designed for teens and adults (13+). The store listing, text and gameplay are aimed at a general older audience, not at children. The game does not use child-directed themes, educational content or characters from children's media.
```

ESRB 10+ already blocks groups below 9; ticking 9-12 shows the "children under 13" warning: untick it.

## 7. Data safety

Where: Policy and programs → App content → Data safety

### Overview

| Question | Answer | Delta |
| --- | --- | --- |
| Collects or shares required user data types? | Yes | |
| All user data encrypted in transit? | Yes (all SDKs use HTTPS) | |
| Account creation methods | My app does not allow users to create an account | own accounts → pick the method + deletion URL |
| Log in with accounts created outside the app? | Yes if Play Games sign-in ships, else No | |
| How are these accounts created | Other: text below | |
| Independent security review | skip | |

```
Players sign in with their existing Google Play Games account. The account is created and managed by Google outside the app; the game itself does not create accounts.
```

### Data types to tick

| Category | Tick | Source |
| --- | --- | --- |
| Location | Approximate location | AdMob (IP) |
| Personal info | User IDs (only with Play Games sign-in) | Play Games player id |
| Financial info | Purchase history | IAP ledger, analytics revenue events |
| App activity | App interactions, Other actions (gameplay: levels, results) | Firebase, Amplitude; AdMob (app launch, taps on ads) |
| App info and performance | Crash logs, Diagnostics | Crashlytics, Firebase |
| Device or other IDs | Device or other IDs | advertising id, Firebase / Amplitude device ids |

Never tick: precise location, name, email, phone, user payment info (Google Play handles cards), messages, photos, audio, files, calendar, contacts, web browsing, health, installed apps, search history.

### Per data type

| Type | Collected / Shared | Ephemerally | Required / Optional | Why collected | Why shared |
| --- | --- | --- | --- | --- | --- |
| Approximate location | ☑ Collected ☑ Shared | No | Required | Analytics, Advertising or marketing | Advertising or marketing |
| User IDs | ☑ Collected | No | Required | App functionality, Account management | — |
| Purchase history | ☑ Collected | No | Required | App functionality, Analytics | — |
| App interactions | ☑ Collected ☑ Shared | No | Required | Analytics, Advertising or marketing, Fraud prevention, security and compliance | Advertising or marketing |
| Other actions | ☑ Collected | No | Required | Analytics | — |
| Crash logs | ☑ Collected ☑ Shared | No | Required | Analytics, Advertising or marketing, Fraud prevention, security and compliance | Advertising or marketing |
| Diagnostics | ☑ Collected ☑ Shared | No | Required | Analytics, Advertising or marketing, Fraud prevention, security and compliance | Advertising or marketing |
| Device or other IDs | ☑ Collected ☑ Shared | No | Required | Analytics, Advertising or marketing, Fraud prevention, security and compliance | Advertising or marketing |

- Shared only where data goes to AdMob for ads (its SDK collects and shares the IP address, interactions, crash logs, performance data and device ids by itself, see [Google's list](https://developers.google.com/admob/android/privacy/play-data-disclosure)); Firebase and Amplitude are service providers acting for us, which Play does not count as sharing.
- Required: there is no in-game switch; UMP consent is regional, not an app toggle.
- Deletion request: through the support email in the privacy policy.

## 8. Declarations that are No

Where: Policy and programs → App content (Government apps, Financial features, Health, News, COVID-19)

| Form | Answer |
| --- | --- |
| Government apps | No |
| Financial features | My app doesn't provide any financial features |
| Health apps | My app does not have any health features |
| News apps | No |
| COVID-19 contact tracing / status | My app is not a publicly available COVID-19 app |

## 9. Store settings

Where: Grow users → Store presence → Store settings

| Field | Answer |
| --- | --- |
| App or game | Game |
| Category | the closest Play genre (Casual / Action / Arcade / Puzzle) |
| Tags | up to 5 matching the core loop |
| Email | support email (`company/accounts.md`) |
| Website | company domain |
| Phone | empty |
| External marketing | On |

## 10. Pricing and distribution

Where: Monetize with Play → App pricing; Test and release → Production → Countries / regions

| Field | Answer |
| --- | --- |
| Price | Free |
| Countries | All except: Russia, Belarus, Eritrea, Cuba, Iran, North Korea, Syria |
| Contains ads (store label) | Yes (from form 3) |

Studio rule for every game: no distribution to states that voted against UN GA resolution ES-11/1 (2022, Russia's aggression against Ukraine) or arm that war (Russia, Belarus, Eritrea), and none under comprehensive US sanctions or on Google's sanctions list (Cuba, Iran, North Korea, Syria; Crimea and the so-called DNR / LNR are blocked by Google inside Ukraine and cannot be picked). In the Console: Add countries / regions → select all → untick each of them that Play lists. Recheck the OFAC programme list when Play adds countries. Same rule for App Store Connect availability.

## 11. Main store listing

Where: Grow users → Store presence → Main store listing

| Field | Answer |
| --- | --- |
| App name | listing title (≤ 30) |
| Short description | listing short (≤ 80) |
| Full description | listing full (≤ 4000) |
| App icon | 512×512 PNG |
| Feature graphic | 1024×500, no alpha |
| Phone screenshots | 2–8 |
| 7-inch / 10-inch tablet screenshots | optional; needed to be featured on tablets |

Creative Fabric fills this page from `store/<slug>/listing.yaml` and the composed shots.

## 12. First release (Internal testing)

Where: Test and release → Testing → Internal testing

| Field | Answer | Delta |
| --- | --- | --- |
| Testers | email list with the team, then "Copy link" for them | |
| Play App Signing | Use Google-generated key (default) | |
| App bundle | the signed release AAB; its package name becomes permanent | |
| Release name | version name, e.g. 0.1.0 (1) | |
| Release notes | en-US: "First internal build." | |
