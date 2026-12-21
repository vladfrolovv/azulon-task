# Ads

Google AdMob, rewarded + interstitial. **`AdsController` owns the rules (ready, caps, one ad at a time, grant); the SDK hides behind `IAdsNetwork`.**

## Shape

| Type | Role |
| --- | --- |
| `IAdsNetwork` | `Initialize`, `IsRewardedReady`, `IsInterstitialReady`, `ShowRewarded(placement)`, `ShowInterstitial(placement)`, `RewardedFinished`, `InterstitialFinished`, `IsAvailable` |
| `AdMobAdsNetwork` | waits for `ConsentController.IsResolved && CanRequestAds`, then `MobileAds.Initialize` once; loads with exponential retry (2^n s, n ≤ 6); test unit ids in debug builds |
| `SimulatedAdsNetwork` | Editor: ready after 1 s, a watch takes 1 s and rewards; logs `[ADS]` |
| `NoAdsNetwork` | desktop |
| `AdsController` | placements, daily limits, interstitial cooldown and grace, no-ads entitlement, pauses the game while an ad shows |
| `IAdsStorage` | per-placement daily counts (PlayerPrefs, `yyyy-MM-dd` + count) |

## Rules that sell and do not churn

- Rewarded is always opt-in, always shows what it gives, never removed by No Ads.
- Interstitial only at a natural break (retry, level end), never in the first session's first minutes (`InterstitialFromLevel`), at most one per `InterstitialCooldown` seconds, none right after a rewarded.
- No Ads (non-consumable IAP) turns interstitials off forever, rewarded stays.
- Pause time and audio while a full-screen ad is up; resume on close.

## Units

One rewarded and one interstitial unit per platform, preloaded once and reloaded after each show. Placements (`AdPlacement` enum: revive, double reward, retry…) travel through analytics, not through AdMob units: fewer ids for the human, one preloaded ad serves every placement.

## Rewarded completion

AdMob may call the reward callback before or after the close callback. Grant only when both happened; on close without reward wait 0.5 s grace before reporting `Skipped`. Reload right after finishing.

## Test ids

| | Android | iOS |
| --- | --- | --- |
| App id | `ca-app-pub-3940256099942544~3347511713` | `ca-app-pub-3940256099942544~1458002511` |
| Rewarded | `ca-app-pub-3940256099942544/5224354917` | `ca-app-pub-3940256099942544/1712485313` |
| Interstitial | `ca-app-pub-3940256099942544/1033173712` | `ca-app-pub-3940256099942544/4411468910` |

## Install

`com.google.ads.mobile` from the OpenUPM scoped registry (`package.openupm.com`, scope `com.google.ads.mobile`). PoP: 11.5.0. App ids go into `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`; an empty iOS app id fails iOS builds, so put the test id there until G10 is done.

## Gotchas

- `MobileAds.RaiseAdEventsOnUnityMainThread = true` before init, or callbacks land off the main thread.
- Real ads only after the app is linked to the store and `app-ads.txt` is live; before that low fill is normal.
- Never click your own live ads; use test ids or register test devices.
- An ad can open and never report back. Put a timeout on the answer, or NEXT stays dead (Cut Cut Rhythm: `AdsController`, `LostAnswerTimeout`).
- A loaded ad goes bad: throw it away after about 55 minutes and when the player's answer about personal ads changes, then load a new one.
- Offer No Ads only when the build has ad unit ids, or the player pays for nothing.
- If No Ads can be granted while an ad is open, answer the waiting call before dropping the ad, or NEXT stays dead.
- The AdMob SDK [collects and shares](https://developers.google.com/admob/android/privacy/play-data-disclosure) interactions, crash logs and performance data by itself. Tick Shared for them in Data safety.
- `OnAdPaid` needs impression-level ad revenue switched on in AdMob.
