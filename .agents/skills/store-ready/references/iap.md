# In-app purchases

Unity IAP 5 (`com.unity.purchasing`, PoP 5.4.4). **The game asks `PurchasesController` to buy; the store answers with a pending order; the controller grants once per transaction id, records it, then confirms.** Unity IAP is reached only through `IStore`.

## Shape

| Type | Role |
| --- | --- |
| `IStore` / `UnityStore` | `Connect(products)`, `TryGetProduct`, `Buy`, `Confirm`, `Restore`; events `Ready`, `Pending`, `Failed`, `Outage`, `Owned` |
| `PurchasesController` | product catalogue from config, price labels (store price, config fallback), grant → ledger → confirm |
| `IPurchaseLedger` | last 64 granted transaction ids (PlayerPrefs) |
| `FakeStore`, `MemoryLedger` | test doubles |

`UnityStore.Connect`: `UnityIAPServices.StoreController()`, subscribe every event, `await Connect()`; on `OnStoreConnected` → `FetchProducts`; on the first `OnProductsFetched` → `Ready` and `FetchPurchases()` (redelivers unconfirmed orders as pending, and reports owned non-consumables).

## Product types

| Type | Example | Grant |
| --- | --- | --- |
| Consumable | currency pack | add currency, save, ledger, confirm |
| Non-consumable | No Ads, starter pack | set entitlement in the save, confirm; restore it from `FetchPurchases` on every launch |

iOS requires a visible **Restore purchases** button (Settings) for non-consumables: `StoreController.RestoreTransactions`.

## Contracts

- Grant, record, confirm, in that order. A crash before confirm makes the store redeliver; the ledger stops a second grant.
- Confirm every known order, even a duplicate: Google refunds unacknowledged purchases after 3 days.
- Leave an unknown product unconfirmed (another build may own it).
- Views never touch the store; analytics subscribes to the controller.

## Ids

`ignorantgames.<game-code>.<item>`, identical in both stores. Prices live in the stores; the config keeps a fallback label for the Editor and offline.

## Gotchas

- Google Play lets you create in-app products only after an AAB with the billing permission is uploaded to any track (Unity IAP adds the permission).
- Test on Android with license testers (free, real flow) from an internal-test install, not a side-loaded APK signed with another key.
- Deferred (Ask to Buy, Google pending payment) arrives as a failure `Deferred`; the approved order comes later as a normal pending.
- Unity IAP on Android starts its own purchase fetch when the app gets focus back, and yours may never answer. Fetch again when the menu opens and on every return, or a reinstalled owner sees ads (Cut Cut Rhythm: `UnityStore.Refresh`).
- Unity IAP 5.4 sends every purchase step with the receipt and an installation id to Unity, without waiting for consent. Name Unity in the privacy policy and count it in Data safety.
- Keep the pending order until the store confirms it. A confirmation that failed is not delivered again before a restart, and Google refunds after 3 days.
- No receipt validation in PoP. Local Google validation: `CrossPlatformValidator` with `GooglePlayTangle` (Services → In-App Purchasing → Receipt Validation Obfuscator, needs the Play license key). Apple needs a server.
