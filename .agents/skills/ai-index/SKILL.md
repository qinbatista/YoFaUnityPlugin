---
name: ai-index
description: Locate the two YoFaUnityPlugin packages, public APIs and receiver-owned adapters.
---

# YoFaUnityPlugin

Ask the developer to choose **Native** or **Unity** and name the target platforms. Use the [installation guide](../../../Docs/Integration/README.md) and the [source map](index.json).

- **Native** uses `YoFaGames.Native.YoFaGamesNative`. Integrate each vendor in the exported platform adapter. Preserve callback bindings and request IDs. [Native reference](../../../NativeMode/Reference.md)
- **Unity** uses `YoFaGames…Controller` facades. The receiver’s configuration selects providers and owns its identifiers. Keep adapter code and generated exports with the receiver. [Provider replacement](../../../Docs/Integration/Providers.md)

Follow the [device checks](../../../Docs/Integration/README.md#verify-on-a-device). Match native logs to C# callbacks, Cloud Save files to the player ID, and Analytics events to the session ID in the selected environment.
