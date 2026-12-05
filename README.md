# YoFaUnityPlugin

Two ways to connect payments, sign-in, ads and other services to a Unity project. Before installing, ask the developer **“Do you want Native adapters after export, or the integrated Unity SDKs? Which platforms?”**

| Mode | Install this package | Where providers are connected |
| --- | --- | --- |
| **Native** · no vendor SDK | `com.yofagames.native-bridge` | Export from Unity, then add providers to the Android Studio or Xcode project. The stock bridge returns marked previews. |
| **Unity** · real Unity SDKs | `com.yofagames.unity-services` | Unity Package Manager resolves the SDKs. Configure the project in Unity and call its service facades. |

In Unity Package Manager, choose **Install package from Git URL** and paste **one** URL. Both packages use the standard Unity build pipeline.

**Native**

```text
https://github.com/qinbatista/YoFaUnityPlugin.git?path=/NativeMode#v1.0.2
```

**Unity**

```text
https://github.com/qinbatista/YoFaUnityPlugin.git?path=/UnityMode#v1.0.2
```

[Configure the selected mode](Docs/Integration/README.md) · [Change a provider or update the package](Docs/Integration/Providers.md) · [Instructions for AI integrations](AGENTS.md)
