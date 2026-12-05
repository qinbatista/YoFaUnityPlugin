# Install SDKs in the exported project

Use this guide after the game owner selects **Native mode**, the platform and the provider for each service. The files in this directory are optional source. The stock Unity package imports none of them. Keep unselected operation branches in the editable native adapter. Once a real provider owns an operation, route its errors, cancellations and pending results back to the game.

## Android Studio

Copy selected Java files alongside `YoFaNativeAdapter.java` in `unityLibrary/src/main/java/com/yofagames/nativebridge/`. Add the selected libraries to the module's Gradle dependencies. Android and iOS have different app IDs, ad units and store configuration. The native app owns network permission, platform registrations, consent and SDK initialization.

| Source | Dependency or configuration | Scope |
| --- | --- | --- |
| `YoFaPlayStore.java` | `com.android.billingclient:billing:8.3.0` | One-time consumables, product lookup, unfinished purchases and explicit consumption. Verify the purchase token and SKU on the game server before granting and finishing. |
| `YoFaPlayGames.java` | `com.google.android.gms:play-services-games-v2:21.0.0` | Register the package, signing certificate and Play Games app ID. Set `com.google.android.gms.games.APP_ID` in the manifest to the app ID resource. Login and silent recovery return the platform player ID. |
| `YoFaLevelPlayRewarded.java` | `com.unity3d.ads-mediation:mediation-sdk:9.7.0` and the selected network adapters | Initialize using the platform app key and resolve the logical placement to its rewarded unit. Pass a dashboard placement name only if configured. |
| `YoFaAdMobRewarded.java` | `com.google.android.gms:play-services-ads:24.7.0` | Set `com.google.android.gms.ads.APPLICATION_ID` in the app manifest. Complete the game's consent flow before loading ads. |
| `YoFaOpenTelemetry.java` | Copy [YoFaOpenTelemetry.gradle](Android/YoFaOpenTelemetry.gradle) into the exported `unityLibrary/` and add `apply from: 'YoFaOpenTelemetry.gradle'` to its `build.gradle` after the Android library plugin. The script selects OpenTelemetry 1.68.0 and the OkHttp 5.4.0 family for compile SDK 36. | Supply the receiver's HTTPS OTLP/HTTP logs endpoint ending in `/v1/logs`. Grant consent, initialize, record and flush. Remote deletion belongs to the receiver's backend. |
| `YoFaFirebaseAnalytics.java` | `com.google.firebase:firebase-analytics` using the receiver's Firebase BoM | Set `firebase_analytics_collection_enabled` to false in the app manifest. Give the adapter one instance and only enable collection after the player's consent. |
| `YoFaFirebaseSave.java` | Android's HTTP client and JSON | Firebase Realtime Database with authenticated per-player access and conditional writes. |
| `YoFaFirebaseConfig.java`, `YoFaFirebaseCrash.java` | The selected `com.google.firebase:firebase-config` and/or `com.google.firebase:firebase-crashlytics` using the receiver's Firebase BoM | Install the receiver's `google-services.json`, Google services plugin and, for Crashlytics, its symbol/mapping upload tooling. |

For example, a receiver that selects Play Billing and Play Games inserts the following before the stock adapter switch. Register sign-out and deletion as owned account operations even if the receiver has yet to implement its backend. A platform player ID alone does not establish a backend session.

```java
if (YoFaPlayStore.handle(activity, operation, argumentsJson, reply)) return;
if (operation.equals("login") || operation.equals("resumeSession")) {
    org.json.JSONObject args = new org.json.JSONObject(argumentsJson);
    if (operation.equals("login") && !args.getString("provider").equals("platform")) {
        reply.failure("This receiver uses platform login.");
        return;
    }
    YoFaPlayGames.login(activity, operation.equals("resumeSession") || args.optString("intent").equals("existingOnly"), reply);
    return;
}
if (operation.equals("signOut") || operation.equals("deleteAccount")) {
    reply.failure("This operation requires the game's account backend.");
    return;
}
```

Keep one `YoFaLevelPlayRewarded`, `YoFaAdMobRewarded` or `YoFaOpenTelemetry` instance per selected provider in the adapter. Call its `handle` method and return when it claims the operation. For example, `if (telemetry.handle(operation, argumentsJson, endpoint, reply)) return;`. The receiver supplies the endpoint. Each platform's alternative ad providers claim the same two operations. Choose one per placement.

## Xcode

Copy the selected `.swift` or `.mm` files into the export and add them to **UnityFramework → Compile Sources**. Compile Objective-C++ with ARC. Link the selected native SDK to UnityFramework, add its resources and required app capabilities, and configure the final app's Info.plist. StoreKit 2 requires iOS 15 or later. Use the receiver's actual active view controller when the provider needs to present UI.

| Source | Native framework or product | Scope |
| --- | --- | --- |
| `YoFaAppleStore.swift` | StoreKit and In-App Purchase capability | Product lookup, verified JWS transactions, unfinished recovery and explicit finish. |
| `YoFaGameCenter.mm` | Add `GameKit.framework` to **UnityFramework → Link Binary With Libraries** and enable Game Center on the app target. | Login or existing-only recovery of the authenticated Game Center player. Bind a cross-platform account separately. |
| `YoFaLevelPlayRewarded.mm` | IronSourceSDK 9.7.0 and selected network adapters | Platform app key, rewarded unit and optional dashboard placement. |
| `YoFaAdMobRewarded.mm` | Google Mobile Ads, including its required dependencies | Configure `GADApplicationIdentifier`, consent and the rewarded ad unit. |
| `YoFaFirebaseSave.swift` | Foundation URLSession | Authenticated Firebase Realtime Database REST and per-slot revisions. |
| `YoFaOpenTelemetry.swift` | Add `OpenTelemetryApi` and `OpenTelemetrySdk` from [opentelemetry-swift-core](https://github.com/open-telemetry/opentelemetry-swift-core) and `OpenTelemetryProtocolExporterHTTP` from [opentelemetry-swift](https://github.com/open-telemetry/opentelemetry-swift) to UnityFramework. Both packages use version 2.6.0. | Keep one instance, supply the receiver's HTTPS OTLP logs endpoint, and forward analytics operations with `[telemetry handle:operation arguments:arguments endpoint:endpoint reply:reply]`. The exporter runs on a serial background queue after consent. |
| `YoFaFirebaseConfig.mm`, `YoFaFirebaseCrash.mm`, `YoFaFirebaseAnalytics.mm` | The corresponding FirebaseRemoteConfig, FirebaseCrashlytics or FirebaseAnalytics product | Include the receiver's GoogleService-Info.plist and configure FirebaseApp once. Disable analytics collection by default with `FIREBASE_ANALYTICS_COLLECTION_ENABLED` until consent. Upload dSYMs for symbolication. |

For example, add the following declaration above `YoFaNativeHandle` in the editable Objective-C++ adapter. A generated Swift interface header from the same target can supply this declaration instead.

```objective-c
@interface YoFaAppleStore : NSObject
+ (BOOL)handle:(NSString *)operation arguments:(NSDictionary *)arguments reply:(YoFaNativeReply)reply;
@end
```

Inside `YoFaNativeHandle`, before the stock list, add the following. For an app with a lower minimum OS, explicitly fail the store operations on unsupported versions.

```objective-c
if (@available(iOS 15.0, *)) {
    if ([YoFaAppleStore handle:operation arguments:arguments reply:reply]) return;
} else if ([@[@"purchase", @"refreshStore", @"finishPurchase"] containsObject:operation]) {
    reply(@"failure", @{}, @"This store requires iOS 15.");
    return;
}
```

For OpenTelemetry, import the target's generated Swift interface in `YoFaNativeAdapter.mm`. In `YoFaNativeHandle`, forward to one instance with the receiving game's `NSString *` endpoint ending in `/v1/logs`. Consent, initialization, tracking and flush share this instance.

```objective-c
static YoFaOpenTelemetry *telemetry;
static dispatch_once_t once;
dispatch_once(&once, ^{ telemetry = [YoFaOpenTelemetry new]; });
if ([telemetry handle:operation arguments:arguments endpoint:receiverTelemetryEndpoint reply:reply]) return;
```

Objective-C++ adapters expose functions named for their files. Copy their function declarations into the editable adapter. For Game Center, call `YoFaGameCenterLogin(presenter, existingOnly, reply)` for the two platform login operations and handle account backend operations explicitly. For ads pass the game arguments, platform IDs and presenter to the selected function. For Firebase Config, Crashlytics and Analytics, call the corresponding `YoFaFirebase…(operation, arguments, reply)` and return on `YES`.

## Store orders and wallet fulfillment

Use the store SKU registered for the receiving app and its matching identifier in the wallet's published purchase. Before enabling checkout, use `YoFaRefreshStore` to find the exact SKU in `Data.productsJson`. The product row contains the numeric decimal string `price`, its `currencyCode` and the localized `displayPrice`. Save the player's checkout quote. Use the original quote when recovering an older order.

| Exported provider | On a successful `YoFaPurchase` | On `YoFaRefreshStore` |
| --- | --- | --- |
| Google Play Billing | `Data.transactionId` contains the purchase token. `Data.receipt` contains Google's original purchase JSON. The matching `Data.transactionsJson` row also carries `purchaseDataSignature`. | Each purchased, unconsumed row contains its original `receipt` and `purchaseDataSignature`. |
| StoreKit 2 | `Data.transactionId` identifies the verified StoreKit transaction. `Data.receipt` retains its signed JWS. The matching `Data.transactionsJson` row additionally carries `appReceipt` when the app's base64 receipt is available. | Each verified unfinished row retains its JWS in `receipt`. Top-level `Data.receipt` carries the app-wide base64 receipt once when available. |

### Redeem on the receiving game's server

Copy [YoFaNativeEconomy.cs](Server/YoFaNativeEconomy.cs) into the receiving .NET 8+ server if it uses Unity Economy. Both mobile frameworks stay in the exported projects. Authenticate the request, bind the store order to that player and load the original quote from the server's order record. The store, app ID, resource ID, reward, authenticated Unity player ID and player access token come from trusted server state. The game forwards the store proof over HTTPS. Keep complete receipts, tokens and signatures out of logs.

```csharp
YoFaNativeEconomy wallet = new(projectId, appId, authenticatedPlayerId, playerAccessToken);
YoFaNativeEconomyQuote quote = new(economyPurchaseId, storeSku, priceInMinorUnits,
    checkoutCurrency, rewardCurrencyId, rewardAmount);
YoFaNativeEconomyGrant grant = isGooglePlay
    ? await wallet.RedeemGooglePlayAsync(quote, transactionId, transactionsJson, cancellation)
    : await wallet.RedeemAppleAppStoreAsync(quote, transactionId, transactionsJson, sharedAppReceipt, cancellation);
```

For a fresh purchase, pass `purchase.Data.transactionsJson` and leave `sharedAppReceipt` null. For recovery, use `refresh.Data.transactionsJson` and pass `refresh.Data.receipt` on Apple. The server sends the original signed purchase data to Economy. A returned grant requires a `VALID` response and the configured currency amount. For a US purchase at USD 3.99, the integer price is `399`. A quote for this project's configured product expects 500 `COINS`.

The Apple adapter reads the legacy app receipt because the Economy Apple endpoint requires this format. If StoreKit needs to refresh the receipt, use the receiving app's user-initiated restore flow before recovering the unfinished order. The signed JWS remains available to a transaction-specific verifier.

Economy applies the reward. Record the grant under the store and original transaction in the player's durable order ledger, return its acknowledgement and then call `YoFaFinishPurchase(productId, transactionId)` in the game. Use `wallet.ReadBalanceAsync(rewardCurrencyId, cancellation)` to read the authoritative balance. On a timeout or duplicate redemption, reconcile the existing order. On older adapter output or a missing Apple app receipt, keep the order unfinished and recover it using `YoFaRefreshStore()`. Apple's Economy endpoint accepts an app receipt without a transaction selector. If it contains multiple transactions for the same SKU, the helper leaves them for transaction-specific reconciliation. [Economy redemption API](https://docs.unity.com/en-us/oas-economy/2.0.0) · [Google one-time purchase verification](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2/getproductpurchasev2) · [Apple receipt fields](https://developer.apple.com/library/archive/releasenotes/General/ValidateAppStoreReceipt/Chapters/ReceiptFields.html)

## Parameter and callback contracts

- **Store.** Query product metadata using the game's registered store SKU. Apple and Google require their own catalog, eligible tester, app identity and signing/installation channel for checkout. Call `YoFaRefreshStore` on launch and on return to the foreground to recover unfinished transactions, including purchases that were previously pending. Securely verify and deliver before finishing. The Android example consumes one-time consumables. [StoreKit](https://developer.apple.com/documentation/storekit/in-app-purchase) · [Play Billing](https://developer.android.com/google/play/billing/integrate)
- **Ads.** Preloading returns the requested logical placement and `rewarded=false`. Display only in response to a player action. LevelPlay can deliver its earned callback after close. If close arrives first, the sample returns `pending`; reconcile through LevelPlay server-to-server rewards and an idempotent wallet. The AdMob example follows Google-served reward ordering. A receiver using mediated rewards must reconcile the selected networks' callback order or server-side verification. [LevelPlay Android](https://docs.unity.com/en-us/grow/levelplay/sdk/android/rewarded-ads-integration) · [LevelPlay iOS](https://docs.unity.com/en-us/grow/levelplay/sdk/ios/migrate-rewarded-ad-unit-api) · [Server-side rewards](https://docs.unity.com/grow/levelplay/platform/settings/server-to-server-callback)
- **Official AdMob test configuration.** Android sample app `ca-app-pub-3940256099942544~3347511713`, rewarded unit `ca-app-pub-3940256099942544/5224354917`. iOS sample app `ca-app-pub-3940256099942544~1458002511`, rewarded unit `ca-app-pub-3940256099942544/1712485313`. Use these only for testing. [Android test ads](https://developers.google.com/admob/android/test-ads) · [iOS test ads](https://developers.google.com/admob/ios/test-ads)
- **Save.** Pass the database root URL, authenticated Firebase UID and a fresh Firebase ID token to `YoFaFirebaseSave.handle`. The receiver obtains these from its signed-in account. Restrict reads and writes at `/players/$uid` to `auth != null && auth.uid === $uid`. The adapter stores bytes under `saves/<slot>`, returns the database ETag as `revision` and uses it as `If-Match` on conditional save. Use Firebase-compatible key characters. The local Emulator Suite accepts an explicit loopback endpoint with `?ns=<demo-project>-default-rtdb`. On an Android emulator, route host loopback via `10.0.2.2`. [Database REST](https://firebase.google.com/docs/reference/rest/database) · [Authentication](https://firebase.google.com/docs/database/rest/auth) · [Firebase emulators](https://firebase.google.com/docs/emulator-suite/connect_rtdb)
- **Config and diagnostics.** The Firebase adapter fetches and activates configured parameters and preserves typed game defaults. `configSource` identifies activation or reuse. Extend the receiver to map any nonempty game attributes to its own Firebase custom signals. Crashlytics acknowledges a queued nonfatal report. Verify delivery in the receiver's dashboard after upload. Firebase Analytics has no client flush method. Its deletion branch clears local measurement and reports the remaining backend operation. [Firebase Remote Config](https://firebase.google.com/docs/remote-config/get-started) · [Crashlytics](https://firebase.google.com/docs/crashlytics/customize-crash-reports)
