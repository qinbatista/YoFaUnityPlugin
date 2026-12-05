# Update or change a provider

## Update the SDK

Keep the installed mode and package ID. In Unity Package Manager, install its Git URL again with the new release tag. Commit the updated manifest and package lock in the receiver. Its ScriptableObject, product mappings, channel adapters and native overlay belong in receiver-owned source control.

## Change ads in Unity mode

Keep the existing placement key, `YoFaGamesAdsController.Show(placementId)` call and `ShowCompleted` subscription. Change only the target platform’s ad provider and unit mapping.

| Provider | Receiver setup |
| --- | --- |
| Unity LevelPlay | The Unity package installs LevelPlay 9.5.1 and External Dependency Manager. Configure the platform’s LevelPlay App Key and ad unit. New mobile rows select `LevelPlay`. |
| Another network | In Package Manager, select **YoFa Unity Services → Samples → Custom Ads → Import**. Add the channel SDK and its assembly reference. Select `Custom` for the target platform. |

For LevelPlay, run **YoFaGameServices → Install LevelPlay Dependencies**. It installs missing native dependency files in `Assets/LevelPlay/Editor/` and reports conflicts with an existing network setup. Review differences against `Samples~/LevelPlay/Assets/LevelPlay/Editor/` in the package. Resolve native dependencies and keep the selected declarations in receiver source control. Projects with an existing Google External Dependency Manager installation must consolidate the resolver before installing the Unity package.

Select the configuration asset. In the Inspector’s **Debug** view, find the target platform in `_platforms`, set `_adsProvider` and, where used, `_adsAppKey`. In the normal Inspector keep the Ads module channel on **Unity**. Edit the platform’s placement ID, then run **Apply Provider Configuration**. The build checks for the selected adapter assembly. Verify load, display, an earned reward, dismissal and failure using the vendor’s test mode.

The [Custom Ads sample](../../UnityMode/Samples~/CustomAds/ChannelAdsService.cs) includes its registrar, assembly and IL2CPP preservation file. In the imported copy, replace the `Skipped` response in `ShowExternalAsync` with the vendor's completion callback. Forward its actual result and grant a reward only on the vendor's earned-reward callback. Commit the imported adapter with the receiver so package updates preserve it.

## Change providers after Native export

Replace the selected operation in the receiver’s Java or Objective-C++ adapter, including its dependency and callback wiring. Keep the public C# method, placement key, request ID and reply shape. Rebuild the edited Gradle or Xcode project, then repeat the call. [Native provider examples](../../NativeMode/Providers~/README.md)

## Change integration modes

Ask the developer to confirm the new mode. The two facades have different APIs. Inventory the calls and unfinished orders, migrate their handlers and settings, remove the old package and install the selected package. Verify purchase recovery and account continuity before switching an existing release.
