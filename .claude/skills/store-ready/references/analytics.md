# Analytics

**Game code never calls an analytics SDK. Trackers subscribe to observables the game controllers already expose, build a payload and hand it to `AnalyticsController`, which fans out to every bound `IAnalyticsSink`.**

## Shape

| Type | Role |
| --- | --- |
| `IAnalyticsSink` | `Track(name, params)`, `SetUserProperty`, `TrackRevenue(AnalyticsRevenue)` |
| `JsonlAnalyticsSink` | Editor and development builds: one JSON line per event in `persistentDataPath` |
| `FirebaseAnalyticsSink` | devices: queues until consent, `SetConsent` (consent mode v2), clips text to 100 chars, user properties to 36 |
| `AmplitudeAnalyticsSink` | devices: dev key in debug builds, prod key in release, `setOptOut` from consent, `logRevenue` |
| `AnalyticsController` | adds the shared context block, fans out |
| `<Area>AnalyticsController` | one tracker per area (session, economy, run, menu), plain C# `IInitializable` |

Bind sinks by platform: JSONL when `Application.isEditor || Debug.isDebugBuild`, Firebase and Amplitude when `Application.isMobilePlatform`.

## Taxonomy

`analytics/taxonomy.json` at the repo root is the source of truth: event, trigger, parameters with types and allowed values. Piece of Peace has `taxonomy.py` (validate, mirror to a Google Sheet). Names camelCase, ≤ 40 chars, ≤ 25 parameters per event (Firebase limits).

Minimum set for a store game:

| Event | When |
| --- | --- |
| `sessionStarted` | boot finished |
| `tutorialStep`, `tutorialCompleted` | onboarding beats |
| `levelStarted`, `levelFinished` (`result`, `durationS`, `level`) | core loop |
| `currencyEarned`, `currencySpent` (`source`/`sink`, `amount`, `balance`) | economy |
| `upgradeBought` | progression |
| `rewardedAdStarted`, `rewardedAdFinished` (`placement`, `result`) | ads |
| `interstitialShown` (`placement`) | ads |
| `storePurchaseStarted`, `storePurchaseFailed`, `<item>Purchased` | IAP |

## Versions and install

| SDK | Install |
| --- | --- |
| Firebase Analytics | `com.google.firebase.app` + `.analytics` tgz in `<repo>/<unity>/GooglePackages/`, referenced as `file:../GooglePackages/…tgz` (Google's scoped registry is gone). PoP: 13.17.0 |
| Amplitude | Unity plugin 2.8 (`amplitude-unity-no-edm-and-dep`) in `Assets/Plugins/Amplitude`, natives via `AmplitudeDependencies.xml` |
| EDM4U | `com.google.external-dependency-manager` git `#v1.2.190` |

## Gotchas

- **Firebase revenue is automatic** (`in_app_purchase` from the store); a manual `purchase` event doubles it. `FirebaseAnalyticsSink.TrackRevenue` does nothing.
- **Amplitude legacy revenue has no currency argument**: price goes in local currency, `currency` rides as a property.
- Timestamp, version, platform, user id are added by the SDKs: not event parameters.
- Nothing per frame. A whole level should send tens of events, not hundreds.
- The Amplitude plugin reads the advertising id by default. Switch it off if the Data safety form says only AdMob and Firebase use it.
- Spaces in the project path break Gradle with the Firebase local repo; see [build.md](build.md).
