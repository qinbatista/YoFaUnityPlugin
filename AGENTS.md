# YoFaUnityPlugin

1. Ask the developer **“Native adapters after export, or the integrated Unity SDKs? Which platforms?”** Record the explicit answer before installing, updating a receiver to a different mode, or editing its manifest.
2. Install one package from the [quick start](README.md). **Native** uses the C# bridge and receiver-owned Android or iOS adapter. **Unity** uses the service facades, provider assemblies and one receiver-owned configuration asset.
3. Keep application calls stable when replacing a provider. Preserve script GUIDs, assembly names, native callback signatures and the receiver’s configuration, identity, credentials and signing. Use the [replacement guide](Docs/Integration/Providers.md).
4. Verify the affected operation in the receiver. Identify the provider and environment. Report preview, Editor, native callback, backend and store results at the level actually observed. Use tester accounts and authorized operations.

Use the [project AI index](.agents/skills/ai-index/SKILL.md) for source and verification routes.
