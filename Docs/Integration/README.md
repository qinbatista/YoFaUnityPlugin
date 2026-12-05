# Connect the selected mode

Ask the developer to select **Native** or **Unity** and the target platforms. Install the corresponding URL in the [quick start](../../README.md). The read-only check below accepts an explicit choice and detects an existing opposite mode.

```sh
python3 Docs/Integration/select_sdk_mode.py --mode native --receiver "/path/to/UnityProject"
```

Use `--mode unity` for Unity SDKs. On Windows, use `py -3`.

## Native

1. Call `YoFaGames.Native.YoFaGamesNative`. For example, `await YoFaGamesNative.YoFaLogin()` returns that request’s result. Check `IsPlaceholder` before using a successful result for an account, reward or purchase.
2. Export the Android Gradle project or build the Xcode project in Unity. Open the generated project in Android Studio or Xcode. Add the chosen vendor SDK and its settings there.
3. Implement the operation in the editable adapter and reply once with its real outcome. Keep the adapter and build settings in the receiving project’s source control so they can be reapplied to a fresh export.

[Android and iOS adapter locations](../../NativeMode/README.md) · [Native provider examples](../../NativeMode/Providers~/README.md)

## Unity

1. Link the receiver to its own Unity Cloud project. Run **YoFaGameServices → Create or Validate Project Configuration**. Open the new asset in `Assets/Scripts/YoFaGameServices/` and fill its service settings. Validation identifies missing fields.
2. Enter the receiver’s store product IDs, ad identifiers, environment and selected services. New mobile rows use Unity Authentication, LevelPlay, Cloud Save, Remote Config and Diagnostics. App Store and Google Play rows also use Unity IAP. Analytics uses Unity Analytics. Purchases need a configured fulfillment backend.
   Run **YoFaGameServices → Install LevelPlay Dependencies** once to add the pinned native SDK and network dependency declarations.
3. Select the target platform. Run **Refresh Code Keys**, then **Apply Provider Configuration** in the YoFaGameServices menu. When using a Unity Build Profile with its own scripting defines, verify the effective player defines match the selection.
4. Subscribe to the facade’s completion event before calling it. For sign-in, call `YoFaGamesAuthenticationController.Instance.Login(YoFaGamesAuthenticationProvider.Unity)` and consume `LoginCompleted`. Ads use `YoFaGamesAdsController.Instance.Show(placementId)` and `ShowCompleted`.

For iOS with LevelPlay, open the exported `Unity-iPhone.xcworkspace`. Xcode 27.2 requires iOS 15 or later for every target. If a Pod still targets iOS 12 or 13, build the workspace with the receiver’s minimum, for example `xcodebuild -workspace Unity-iPhone.xcworkspace -scheme Unity-iPhone -destination 'generic/platform=iOS' IPHONEOS_DEPLOYMENT_TARGET=15.0 build`.

## Verify a Unity IAP integration

Use the same signed Release build for store testing and retail. Record the receiver’s Unity project, effective UGS environment, store, application ID and catalog revision before opening the shop.

| Installation | UGS environment | Store evidence |
| --- | --- | --- |
| Configured Debug player | The SDK default is `stage` | A native test purchase requires the selected store and its test account. |
| TestFlight or App Review | `production` for a production Release | The receipt verifier must accept Apple-signed Sandbox transactions for this app. |
| App Store | The same `production` environment | Verify Apple-signed Production transactions for the retail wallet. |
| Google Play | The environment configured for that player | A license tester chooses a Play test payment method. The server checks the verified purchase token and Google’s `testPurchaseContext`. An internal test track can also charge real money. |

1. **Verify routing.** The configuration asset selects Debug or Production. Packaged native configuration and an iOS-specific environment may override that default. Read the installed settings and the SDK’s initialized environment, then check the authenticated backend response. For a production receiver that accepts store tests, bind balances, spends, grants and replay records to the verified test or retail wallet. The receiver owns that policy and the receipt-verification service. [Apple Sandbox](https://developer.apple.com/documentation/storekit/testing-in-app-purchases-with-sandbox) · [Google Play billing tests](https://developer.android.com/google/play/billing/test) · [Google purchase context](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2)
2. **Open the normal shop.** Subscribe to `StoreStateCompleted` before `RefreshStore`. Check the authenticated user, `HasStoreMetadata`, `HasCompletePurchaseInventory`, the exact platform SKU, `AvailableToPurchase` and the native localized price. Keep checkout disabled when only a wallet balance is available. Pass the displayed row, its user ID and a page cancellation token to `PurchaseDisplayedProduct` on an explicit tap.
3. **Follow one transaction.** Store pending starts verification. A ReceiverServer adapter submits the original Apple signed transaction or the Google receipt containing the purchase token, and the server verifies the store, product and authenticated account. It durably grants once, then the SDK confirms the same order and reads the balance including that grant. Use the final `PurchaseCompleted` result and refresh the authoritative balance. Reopening the shop or relaunching must recover the same pending order and grant.
4. **Exercise the boundary on an authorized device.** Record a cancellation, an interrupted or retried order and one successful store test. Match the installed build, store sheet, non-secret transaction/grant references and wallet balance before and after a cold launch. For a production backend, verify that the retail wallet did not receive the test credit. Keep raw receipts, tokens and signing credentials out of logs.

A receiver that keeps separate test and retail balances implements `IInAppPurchaseWalletPartitionedBalances` alongside `IInAppPurchaseWalletBackend`. For an ordinary shop refresh the backend receives a null `requiredGrantId` and reads the active wallet. For confirmation or recovery of a particular order it receives that order's exact grant and proves inclusion in its original wallet. Test both reads after a purchase, including a refresh after the active wallet changes.

The installed Unity package contains the facade in `Runtime/_Core/IAP/YoFaGamesIAPController.cs`, the wallet interface in `Runtime/_Core/IAP/InAppPurchaseWalletBackend.cs` and the actual store dispatch and confirmation callbacks under `Runtime/_Core/IAP/_Providers/UnityIAP/`. The SDK source checkout carries the corresponding files under `Assets/Scripts/YoFaGameServices/_Core/`.

## Verify on a device

- **Native.** Add `NSLog(@"YoFa native %@", operation);` inside the exported iOS adapter, or `android.util.Log.i("YoFaNative", operation);` inside the Android adapter. Keep its reply, rebuild and install. Call `YoFaLogin()` and match the device log for `login` to the C# result. The stock reply has `IsPlaceholder == true`.
- **Unity.** Sign in, save a uniquely named file and read it after restarting the app. In the same Unity Dashboard environment, find the returned player ID under **Player Management → State → Player files**. For Analytics, match the device’s `AnalyticsService.Instance.SessionID` to an accepted event in **Analytics → Event Browser**.

[Update a package or switch ad providers](Providers.md)
