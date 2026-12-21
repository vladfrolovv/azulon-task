---
name: app-store-privacy
description: Fill the App Privacy section ("nutrition label") in App Store Connect for a studio game (Ignorant Games or Wildery) - which data types to tick and, for each, the purposes, linked-to-user and tracking answers, as two ready-to-click tables. Use whenever anyone asks "дай апп прівасі для іос", "app privacy", "заповни App Privacy", "privacy nutrition label", "що тікати в App Store Connect", "data collection для аппстору", pastes the App Store Connect Data Collection form, or asks what an iOS build collects.
---

# App Store privacy

App Store Connect → the app → App Privacy. The user clicks, the agent answers. iOS twin of Data safety in skill `google-play`.

## Steps

1. Read the game page (`games/<game>.md`): SDKs, ids, existing **App Privacy** answers.
2. Check the code for what really ships on iOS (ground truth beats the page):
   - Packages / plugins: ads SDK, analytics SDKs, Crashlytics, IAP, sign-in (Game Center, Apple, Google), cloud save, chat, user content.
   - Analytics sinks: which events and user properties are sent (purchase events → **Purchases**), whether a user id is set (`setUserId` → **User ID**).
   - ATT: an `ATTrackingManager` request / `NSUserTrackingUsageDescription` means IDFA is used → **tracking = Yes**.
   - Debug-only sinks and consoles (`Debug.isDebugBuild`, SRDebugger) do not count.
3. Start from the defaults in [data-types.md](references/data-types.md), apply the deltas, post the output below.
4. Write the answers that differ from the defaults onto the game page under **App Privacy**; a default that turned out wrong goes back into data-types.md.

## Output: always exactly this

One line first: **Do you or your third-party partners collect data from this app? → Yes**, and **tracking → Yes / No** (Yes whenever the build shows the ATT prompt).

**Table 1: data types to tick** - in App Store Connect order.

| Category | Data type | Collected by |
| --- | --- | --- |

Then one line: **Leave unticked:** every other category, listed by name.

**Table 2: per data type** - one row per ticked type, the three follow-up questions App Store Connect asks.

| Data type | Purposes | Linked to user? | Used for tracking? |
| --- | --- | --- | --- |

Purposes use App Store Connect labels exactly: Third-Party Advertising, Developer's Advertising or Marketing, Analytics, Product Personalization, App Functionality, Other Purposes.

After the tables: at most three short notes, only for answers that are not obvious (why tracking is Yes, a judgement call on Linked, something to verify). No essays. When the user pastes a form, answer exactly those fields in its order.

## Rules

- **Tracking**: personalized ads with IDFA after ATT = tracking. Mark Device ID, Advertising Data, Coarse Location, Product Interaction as tracking. Saying No while the app shows the ATT prompt is a review rejection.
- **Linked**: no accounts → only Device ID is Linked (it is an identifier itself). With a sign-in or `setUserId`, everything analytics collects becomes Linked. Over-declaring Linked is safe; under-declaring is not.
- **Payment info**: never - StoreKit takes the payment outside the app.
- **Optional disclosure** (Apple's exemption) never applies to our SDK data: it is ongoing, and used for ads or analytics.
- Unknown values are `?`, never guessed. Point the user to Google's "Google Mobile Ads SDK – Apple App Store data disclosure" page when AdMob's list matters; it is the source for AdMob.
