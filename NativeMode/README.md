# Native mode

This Unity package has two engine dependencies, JNI and JSON serialization. Payments, sign-in, ads and other vendor SDKs are integrated in the exported native project.

1. Ask the developer to confirm **Native** and the target platforms. Install the Native Git URL from the main README or copy this directory into `Packages/com.yofagames.native-bridge/`. A caller with an asmdef references `YoFaGames.Native`.
2. Call the C# facade on the Unity main thread. `await YoFaGamesNative.YoFaLogin()` returns one result. A stock adapter returns `IsPlaceholder == true` for previews.
3. Export, install the chosen SDK in its native target, and implement the operation in the editable file below.

| Target | Editable file in the exported project |
| --- | --- |
| Android Studio | `unityLibrary/src/main/java/com/yofagames/nativebridge/YoFaNativeAdapter.java` |
| Xcode · UnityFramework | `Libraries/YoFaNative/YoFaNativeAdapter.mm` |

## Preserve the callback bridge

Keep the generated `YoFaNativeBridge.java`, `YoFaNativeBridge.mm`, iOS adapter header and C# transport. Use the supplied reply once per request. Append export preserves an existing adapter. Keep dependencies, entitlements and edited sources in a receiver-owned overlay for clean exports.

[Public methods and reply examples](Reference.md) · [Ready-to-copy provider sources](Providers~/README.md)
