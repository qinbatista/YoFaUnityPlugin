# Native API and export reference

Call the facade on the Unity main thread from the game's normal buttons and lifecycle. Each call returns a task for that request. A missing or broken mobile bridge returns a failure. A stock adapter explicitly requests the same in-memory preview used in the Editor and desktop players.

```csharp
using YoFaGames.Native;

YoFaGamesNativeResult login = await YoFaGamesNative.YoFaLogin();
if (login.Succeeded) ShowAccount(login.Data.userId, login.IsPlaceholder);

YoFaGamesNativeResult purchase = await YoFaGamesNative.YoFaPurchase(selectedProductId);
if (purchase.IsPlaceholder && purchase.Succeeded) ShowPurchasePreview(purchase.Data.productId);
else if (purchase.Succeeded) await VerifyAndFulfillOnGameServer(purchase.Data);
else ShowPurchaseStatus(purchase.Status, purchase.Message);
```

The three UI functions and server fulfillment in this example belong to the game. A preview can drive the same UI success branch. Keep preview purchases, identities and ad rewards in test state. For a real payment, verify the signed transaction or Play purchase token on the trusted backend, grant idempotently, and then call `YoFaFinishPurchase`. Recover unfinished transactions on store entry. One store, account or ad operation can be active in its group at a time.

For a receiving game that uses Unity Economy, the exported payment adapters supply the store proof through the existing result fields. The optional .NET server client submits it and reads the player's balance. [Payment proof fields and server example](Providers~/README.md#store-orders-and-wallet-fulfillment)

## Frozen game and export methods

The class is `YoFaGames.Native.YoFaGamesNative`. The v1 operation names are case-sensitive. The stock bridge keeps no remote or durable state. A valid call returns preview success with the data below. Missing slots, stale revisions, missing accounts and analytics without consent exercise the corresponding failure paths. [Locked operation list](Tests~/operations-v1.txt)

| Game method | Export operation | Input and completion |
| --- | --- | --- |
| `YoFaPurchase` | `purchase` | `productId` → matching product and transaction ID. Real adapters may supply a receipt. |
| `YoFaRefreshStore` | `refreshStore` | Zero or more `productIds` → `productsJson`, `transactionsJson`; `walletJson` is reserved for verified backend balances. |
| `YoFaFinishPurchase` | `finishPurchase` | `productId`, `transactionId` → settlement acknowledgement after game-server fulfillment. |
| `YoFaLogin` | `login` | `provider` (default `platform`) and `intent` (`signInOrCreate` or `existingOnly`) → `userId`. |
| `YoFaResumeSession` | `resumeSession` | Recover the current account without creating one. |
| `YoFaSignOut` | `signOut` | Clear the game's session. Platform sign-out capabilities are provider-specific. |
| `YoFaDeleteAccount` | `deleteAccount` | `expectedUserId`. A real adapter checks the authorized identity and the game's confirmed deletion procedure. |
| `YoFaSetAnalyticsConsent` | `setAnalyticsConsent` | `consent`. Await acceptance before initializing. Withdrawal immediately disables tracking in C#. |
| `YoFaInitializeAnalytics` | `initializeAnalytics` | Initialize the chosen measurement SDK after consent. |
| `YoFaTrack` | `track` | `eventName` and optional `parametersJson` with primitive fields. |
| `YoFaFlushAnalytics` | `flushAnalytics` | Flush the initialized provider. Confirm backend ingestion separately. |
| `YoFaRequestAnalyticsDeletion` | `requestAnalyticsDeletion` | Stop collection and request the provider's deletion workflow. |
| `YoFaLoadAd` | `loadAd` | `placementId`, `format` → loaded placement. Preload has no reward. |
| `YoFaShowAd` | `showAd` | Same arguments → matching placement and `rewarded`. Rewarded is the default format. Grant once after a trusted earned result. |
| `YoFaSave` | `save` | `slotId`, bytes and optional expected revision → new revision. Native wire fields are `dataBase64` and `expectedRevision`. |
| `YoFaLoad` | `load` | `slotId` → matching slot, `dataBase64` and revision. Decode with `Convert.FromBase64String`. |
| `YoFaDeleteSave` | `deleteSave` | Delete the specified slot in the authenticated player's scope. |
| `YoFaFetchConfig` | `fetchConfig` | Optional `defaultsJson` and `attributesJson` → `valuesJson` and provider `configSource`. Preview echoes the supplied defaults. |
| `YoFaReportCrash` | `reportCrash` | `message` and optional `stackTrace` → acknowledgement of a controlled nonfatal report. |

## Edit the exported project

| Target | Editable file | Native dependencies |
| --- | --- | --- |
| Android Studio | `unityLibrary/src/main/java/com/yofagames/nativebridge/YoFaNativeAdapter.java` | Declare SDKs in the exported `unityLibrary/build.gradle` and add the vendor's Android manifest settings. The bridge enters the Android UI thread and supplies the current Activity. |
| Xcode | `Libraries/YoFaNative/YoFaNativeAdapter.mm` | Add sources and SDKs to `UnityFramework`, with required resources, app capabilities, URL handlers and Info.plist entries on the app target. The adapter receives calls on the main queue. |

### Preserve the callback bridge

Keep the generated callback source byte-for-byte as exported when integrating a provider. Put vendor calls and their completion handlers in the editable adapter or in native helpers called by that adapter.

| Target | Keep unchanged | Preserve these bindings |
| --- | --- | --- |
| Android | `unityLibrary/src/main/java/com/yofagames/nativebridge/YoFaNativeBridge.java` | Keep `dispatch`, `Listener.complete`, `Reply`, and the generated JNI keep rules in `unityLibrary/proguard-unity.txt`. The adapter uses the `Reply` it receives. |
| iOS | `Libraries/YoFaNative/YoFaNativeBridge.mm` and `Libraries/YoFaNative/YoFaNativeAdapter.h` | Keep the `YoFaNativeDispatch` symbol, the `YoFaNativeReply` block signature, and both `.mm` sources in the `UnityFramework` target. The adapter uses the block it receives. |

Keep the C# facade, its platform transport, and its completion dispatcher from the selected SDK version. Preserve operation names, reply statuses and data fields. The bridge supplies the original request ID, delivers the result on the Unity thread and accepts one terminal reply per request.

Insert the provider branch **before** the stock switch or preview list and return once the SDK accepts the request. The supplied completion object can outlive the entry call. Use the SDK's completion handler for checkout, login and paid content. An unfinished purchase returns `pending`. Map cancellation, unsupported capabilities, network errors and rejected credentials to the corresponding outcome. Reserve preview replies for operations with no configured provider.

The export hook refreshes the transport and writes the editable adapter only when its destination is missing. An append export preserves an adapter that is still present. Keep edited adapters, build dependencies and entitlements in the receiving native project's version control or export overlay. Reapply that overlay to fresh exports.

### Check an adapter edit in a native build

For a log-only check, add the following line inside the Android adapter's `handle` method before the `switch`.

```java
if ("login".equals(operation)) android.util.Log.i("YoFaNativeProbe", "Native adapter received login");
```

Inside the iOS adapter's `YoFaNativeHandle` function, add the following line before the preview operation list.

```objective-c
if ([operation isEqualToString:@"login"]) NSLog(@"Native adapter received login");
```

Keep the stock `reply.placeholder()` or `reply(@"placeholder", @{}, @"")` path for this check. Rebuild the exported project with Gradle or Xcode and call `YoFaLogin()` once in the installed app. Check for the new native log in Android Logcat or the Apple runtime log and one game-side result with `Succeeded` and `IsPlaceholder` both true. Compare the exported callback sources with the SDK templates and remove the temporary log after testing.

### Forward a provider login result

Here `gameAccountId` is the identifier from the actual provider callback. The app maps its own authentication, cancellation and error outcomes to these calls. Other operations continue using their own selected implementations.

```java
reply.success(new org.json.JSONObject().put("userId", gameAccountId).toString());
// Other terminal outcomes: reply.cancelled(reason), reply.pending(reason), reply.failure(reason).
```

```objective-c
reply(@"success", @{@"userId": gameAccountId}, @"");
// Other statuses: @"cancelled", @"pending", @"failure".
```

## Select a real provider

The optional sources under `Providers~/` are receiver-side examples. Copy only the selected source into the export and connect the operations it owns. Each game's production IDs and account links stay with that game. [Post-export provider setup](Providers~/README.md)

| Service | Existing Unity mode | Native choices |
| --- | --- | --- |
| Purchase | Unity IAP plus the selected wallet | Apple StoreKit 2 or Google Play Billing. Both have copyable adapters. |
| Login | Unity Authentication with optional Game Center or Play Games | Native GameKit and Play Games v2 entry points. The game owns account binding, backend sign-out and deletion. |
| Analytics | Unity Analytics | Firebase Analytics or OpenTelemetry on Android and iOS. Configure the receiver's Firebase app or OTLP logs collector and honor consent. |
| Ads | LevelPlay or the selected Unity provider | LevelPlay and AdMob each have native Android and Apple rewarded adapters. Each provider needs its own app and unit IDs. |
| Cloud Save | Unity Cloud Save | Android and Apple Firebase Realtime Database adapters scope bytes and revision-checked saves to the authenticated player. |
| Remote Config | Unity Remote Config | Android and Apple Firebase Remote Config adapters fetch and activate provider parameters over the game defaults. |
| Crash Reporting | Unity Diagnostics | Android and Apple Crashlytics adapters queue a controlled nonfatal. Dashboard receipt requires a separate check. |
| Multiplayer | Connection extension point | No shipped network provider or v1 operation. |

A provider marked as a choice needs game-specific setup. The stock Native package runs with only the C# facade, the export hook and the dependency-free mobile transport.
