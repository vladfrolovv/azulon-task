---
name: google-play
description: Register and publish a studio game (Ignorant Games or Wildery) on Google Play - the main skill for creating an app in Play Console; references/app-content.md is the source of every form answer. Store listing texts and art (512 icon, 1024x500 feature graphic, 9:16 phone screenshots with captions) and every Play Console form answer (content rating / IARC, target audience, data safety, ads, app access, advertising ID, store settings) as ready-to-click tables. Use whenever anyone asks to register or create an app ("зареєструй застосунок", "заведи апку в Play", "реєструємо гру", "create app in Play Console"), says "викладаємо в гугл плей", "заливаємо в Play", "store listing", "data safety", "content rating", "IARC", "target audience", pastes a Play Console form, or asks what to answer in Play Console.
---

# Google Play

Second half of shipping: the build is store ready (skill `store-ready`), now the Play Console has to be filled. The user clicks, the agent prepares everything and answers every form.

## Registering an app: start here

[app-content.md](references/app-content.md) is the main reference for registering any app: its sections 0–12 are the Play Console pages in order (create app → App content forms → store settings → listing → first release), filled for our stack, with a **Delta** column per game. Every registration walks it top to bottom, one form at a time, with the user clicking:

1. Read the game page (`games/<game>.md`): **Human tasks**, **Launch**, existing form answers and deltas.
2. Check the code for the deltas (ads, IAP, analytics SDKs, login, chat, consent) before answering.
3. Post the next form as a table in Console order; the user fills it and returns the result (rating, warnings). With a Creative Fabric project, the same pages live in `mt ui` → Store → Play Console (`store/<slug>/play-console.yaml`): fill that file with the game's answers so the user can step through and come back.
4. Write the answers that differ from the defaults onto the game page; a default that turned out wrong goes back into app-content.md.

## How to answer

- Start from the game: its CLAUDE.md, `games/<game>.md` in the vault (IGNORANT-Games/ignorant-games-vault, local path per machine), and the code for what really ships (ads SDK, analytics sinks, IAP products, login, cloud save, chat). Answers follow the shipped build plus anything the user says will be in the release build.
- **Tables, not prose.** One table per Console page or form, every field of the form in it, columns for every sub-question (e.g. Data safety: Collected / Shared, Ephemerally, Required, Why collected, Why shared). Never make the user ask twice for a missing column.
- Console in Ukrainian → post the tables from [app-content-uk.md](references/app-content-uk.md), question text and option labels exactly as there, no paraphrase. One form = one table with every row filled in: no "same as above", no answers split over several tables. When the user pastes a form, correct its labels in that file in the same session.
- **The whole questionnaire at once.** Forms that open new questions after an answer (content rating, Data safety) are posted to the last step in one message, follow-ups included, before the user starts filling. Never hand out answers screen by screen. A follow-up nobody has seen yet still gets our answer, marked as our wording.
- Short reason lines only where an answer is not obvious. No essays.
- When the user pastes a form, answer exactly those fields in the form's order with the option labels as Play spells them.
- Texts the user pastes into the Console go in fenced blocks.
- Deliverable files are sent one by one (each screenshot as its own file). Contact sheets are for the agent's own review, never a deliverable.

## Phases

1. **Listing assets**. Game page has a **Store page** section with a Creative Fabric slug → texts, keywords, screenshots, feature graphic and icon come from CF skills `aso` / `store-page` (`mt store`), order in the vault guide `guides/launch.md`; this skill only checks them against Play rules. No CF slug → [listing.md](references/listing.md): title, short description, full description (short: ~400 chars), icon 512, feature graphic, 2–8 phone screenshots. Output folder in the game repo `StoreListing/GooglePlay/`, scripts in `StoreListing/tools/`.
2. **App content forms** → [app-content.md](references/app-content.md): post all tables at once in Console order, filled for this game; then answer pasted forms as they come. With a CF slug, `mt store sdks <slug>` lists what the shipped SDKs collect: use it to check the Data safety deltas.
3. **Write back**: `games/<game>.md` (listing done, **Store page** stages, form answers that differ from the defaults, ids), and this skill when Play changed a form or a default turned out wrong.

## Defaults for our stack

AdMob (rewarded + interstitial) with UMP, Firebase Analytics + Crashlytics, Amplitude, Unity IAP (consumables + No Ads), optional Google Play Games sign-in. Target audience 13+. Every table in [app-content.md](references/app-content.md) is filled for this stack; per game only the deltas change (no ads, no IAP, login, chat, user content, real gambling, location use).
