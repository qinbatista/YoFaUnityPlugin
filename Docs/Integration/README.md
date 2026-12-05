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

## Verify on a device

- **Native.** Add `NSLog(@"YoFa native %@", operation);` inside the exported iOS adapter, or `android.util.Log.i("YoFaNative", operation);` inside the Android adapter. Keep its reply, rebuild and install. Call `YoFaLogin()` and match the device log for `login` to the C# result. The stock reply has `IsPlaceholder == true`.
- **Unity.** Sign in, save a uniquely named file and read it after restarting the app. In the same Unity Dashboard environment, find the returned player ID under **Player Management → State → Player files**. For Analytics, match the device’s `AnalyticsService.Instance.SessionID` to an accepted event in **Analytics → Event Browser**.

[Update a package or switch ad providers](Providers.md)
