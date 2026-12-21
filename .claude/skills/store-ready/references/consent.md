# Consent (GDPR, US states, ATT)

**Boot waits for the consent answer before the first scene; analytics and ads start only on what `ConsentController` reports.** Google UMP (ships inside the AdMob plugin) is the consent authority everywhere; the messages themselves are configured in AdMob → Privacy & messaging (human checklist G11).

## Shape

| Type | Role |
| --- | --- |
| `IConsentAuthority` | `UpdateInfo`, `ShowFormIfRequired`, `ShowPrivacyOptions`, `CanRequestAds`, `IsPrivacyOptionsRequired` |
| `UmpConsentAuthority` | `ConsentInformation.Update` → `ConsentForm.LoadAndShowConsentFormIfRequired`; debug geography EEA in development builds |
| `SimulatedConsentAuthority` | Editor: resolves at once, or shows a fake sheet when the debug geography is EEA |
| `ConsentController` | `Resolve()` (awaited by boot), `IsResolved`, `Changed`, `IsAnalyticsGranted`, `IsAdsGranted`, `CanRequestAds`, `ShowPrivacyOptions()` |
| `TcfConsentReader` | reads `IABTCF_gdprApplies` and `IABTCF_PurposeConsents` (Android default SharedPreferences, iOS `NSUserDefaults` via PlayerPrefs) |

Grants: when `gdprApplies` is 0 everything is granted. Otherwise analytics needs TCF purposes 1 and 10 (store, improve services), personalised ads need 3 and 4. `CanRequestAds` is UMP's own answer and gates `MobileAds.Initialize`.

## Flow

1. Boot: `await consent.Resolve()` before loading the first gameplay scene, after Addressables init.
2. UMP update → form if required. On iOS, a published IDFA explainer makes UMP show the explainer and then the ATT system prompt.
3. `Changed` fires; Firebase `SetConsent` + `SetAnalyticsCollectionEnabled`, Amplitude `setOptOut`, AdMob `Initialize` once `CanRequestAds`.
4. Settings has a PRIVACY row, visible when `IsPrivacyOptionsRequired`, calling `ShowPrivacyOptions` → `Changed` again.

## Native defaults

- Android: an `.androidlib` manifest sets `firebase_analytics_collection_enabled` and `google_analytics_default_allow_analytics_storage`, `_ad_storage`, `_ad_user_data`, `_ad_personalization_signals` to `false`, so nothing is collected before the answer.
- iOS: the same keys in `Info.plist` (`FIREBASE_ANALYTICS_COLLECTION_ENABLED`, `GOOGLE_ANALYTICS_DEFAULT_ALLOW_*`) via a post-process build step, plus `NSUserTrackingUsageDescription` (AdMob settings asset → User Tracking Usage Description).

## Gotchas

- Read Apple's tracking answer too: UMP says nothing about a refusal outside the EEA, and personal ads would stay on (Cut Cut Rhythm: `ITrackingAnswer`).
- A first launch without internet gets no answer. Ask again during the game, but show the form only in the menu.
- After a refusal turns into a yes, send the user properties again: the SDK dropped them.
- Unity's own engine diagnostics ignore consent. Switch them off (`EngineDiagnosticsSettings.enabled = false`) or name them in the policy.
- Batch mode (tests, captures) resolves consent immediately; never block a headless run on UMP.
- UMP needs a published message in AdMob or the form never shows; outside the EEA it is usually `NotRequired`, which is correct.
- Test the form with `DebugGeography.EEA` and the device's hashed id from the log; reset with `ConsentInformation.Reset()` (debug console).
- Download the form (`ConsentForm.Load`) in the boot step that has the timeout, and only show it afterwards: the time the player reads the form must not count as a slow boot.
- Outside the EEA and the UK nobody is asked, so give those players their own switch in the menu (Cut Cut Rhythm: `Data sharing`). Data safety answers depend on it.
- Publish the US states message only when the game reads the GPP string; otherwise a player opts out and the analytics go on.
- No published GDPR message plus strict gating means silent analytics for every new player. Check it before the first release, it looks like a broken SDK.
- Piece of Peace uses the Wildery GDPR plugin (own bottom sheet + UMP). Ignorant Games games use UMP alone, no Wildery code.
