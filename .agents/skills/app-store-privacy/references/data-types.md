# App Privacy defaults

Filled for our default stack: AdMob (rewarded + interstitial) with UMP and the ATT prompt, Firebase Analytics + Crashlytics, Amplitude (device id only, no `setUserId`), Unity IAP (consumables + No Ads), no accounts. **Delta** says when a game answers differently.

## Header questions

| Question | Answer | Delta |
| --- | --- | --- |
| Do you or your third-party partners collect data from this app? | Yes | |
| Is data used to track users? | Yes | no ATT prompt and non-personalized ads only → No |

## Table 1: data types to tick

| Category | Data type | Collected by | Delta |
| --- | --- | --- | --- |
| Location | Coarse Location | AdMob, Firebase, Amplitude (IP → country / city) | |
| Identifiers | Device ID | AdMob (IDFA after ATT, else IDFV), Firebase app instance id, Crashlytics install id, Amplitude device id | |
| Identifiers | User ID | - | tick with Game Center / Apple / Google sign-in, cloud save or `setUserId` |
| Purchases | Purchases | purchase events to Amplitude / Firebase, Firebase automatic in-app purchase events | no IAP → skip |
| Usage Data | Product Interaction | level, tutorial, session events; Firebase automatic events | |
| Usage Data | Advertising Data | AdMob impressions / clicks, own ad events | no ads → skip |
| Diagnostics | Crash Data | Crashlytics | |
| Diagnostics | Performance Data | AdMob (per Google's disclosure) | no ads → skip |
| Diagnostics | Other Diagnostic Data | AdMob, Crashlytics device / OS info | |

Leave unticked: Contact Info, Health & Fitness, Financial Info, Precise Location, Sensitive Info, Contacts, User Content, Browsing History, Search History, Surroundings, Body, Other Data. Deltas: chat or UGC → User Content (Other User Content / Gameplay Content); email login or support form in-app → Email Address.

## Table 2: per data type

| Data type | Purposes | Linked to user? | Used for tracking? |
| --- | --- | --- | --- |
| Coarse Location | Third-Party Advertising, Analytics | No | Yes |
| Device ID | Third-Party Advertising, Analytics, App Functionality | Yes | Yes |
| User ID (delta) | App Functionality, Analytics | Yes | No |
| Purchases | Analytics | No (Yes with User ID) | No |
| Product Interaction | Analytics, Third-Party Advertising | No (Yes with User ID) | Yes |
| Advertising Data | Third-Party Advertising, Analytics | No | Yes |
| Crash Data | App Functionality | No | No |
| Performance Data | Analytics, Third-Party Advertising | No | No |
| Other Diagnostic Data | App Functionality, Analytics | No | No |

No ATT prompt → every "Yes" in the tracking column becomes No.

## Gotchas

- Amplitude `useAdvertisingIdForDeviceId` makes Amplitude part of tracking too; by default it uses IDFV.
- Amplitude initialised only after consent is still collected data.
- Debug-build sinks (JSONL, SRDebugger) do not count.
