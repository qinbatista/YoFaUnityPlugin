using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public static class CrashReportingProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("CrashReporting", "None", "", "", "YoFaGameServices.Core.CrashReporting.Null", true),
            new ProviderBuildDefinition("CrashReporting", "Fake", "", "", "YoFaGameServices.Core.CrashReporting.Fake", true),
            new ProviderBuildDefinition("CrashReporting", "UnityDiagnostics", "GS_CRASH_UNITY", "com.unity.services.cloud-diagnostics", "YoFaGameServices.Core.CrashReporting.UnityDiagnostics", true, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther, ServicePlatform.WindowsStandalone, ServicePlatform.MacStandalone, ServicePlatform.LinuxStandalone),
            new ProviderBuildDefinition("CrashReporting", "Sentry", "GS_CRASH_SENTRY", "io.sentry.unity", "YoFaGameServices.Core.CrashReporting.Sentry", false),
            new ProviderBuildDefinition("CrashReporting", "FirebaseCrashlytics", "GS_CRASH_FIREBASE", "com.google.firebase.crashlytics", "", false),
            new ProviderBuildDefinition("CrashReporting", "Custom", "GS_CRASH_CUSTOM", "", "", false)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(CrashReportingProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
