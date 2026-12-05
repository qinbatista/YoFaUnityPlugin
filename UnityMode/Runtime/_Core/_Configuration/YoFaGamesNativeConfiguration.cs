using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    [Serializable]
    public sealed class YoFaGamesNativeProductMapping
    {
        public string productId;
        public string appleProductId;
        public string googlePlayProductId;
    }

    [Serializable]
    public sealed class YoFaGamesNativeAdsMapping
    {
        public string placementId;
        public string appleUnitId;
        public string googlePlayUnitId;
    }

    /// <summary>Non-secret native handoff values. Logical catalog keys and the compiled Cloud binding are immutable.</summary>
    [Serializable]
    public sealed class YoFaGamesNativeConfigurationDocument
    {
        public int schemaVersion;
        public string revision;
        public string expectedUnityCloudProjectId;
        public string expectedApplicationIdentifier;
        public string gameName;
        public string environmentName;
        public string remoteConfigEnvironmentId;
        public string levelPlayIOSAppKey;
        public string levelPlayAndroidAppKey;
        public List<YoFaGamesNativeProductMapping> products;
        public List<YoFaGamesNativeAdsMapping> adsPlacements;
        public List<string> analyticsEvents;
    }

    /// <summary>Loads the packaged native configuration before any facade can consume the SO.</summary>
    public static class YoFaGamesNativeConfiguration
    {
        public const string FileName = "yofa-gameservices.json";
        public const int SchemaVersion = 1;
        private const int MaximumBytes = 131072;
        private static YoFaGameServicesProjectConfiguration _effectiveConfiguration;
        private static Exception _loadFailure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayerState()
        {
            _effectiveConfiguration = null;
            _loadFailure = null;
        }

        internal static YoFaGameServicesProjectConfiguration LoadForPlayer(YoFaGameServicesProjectConfiguration source)
        {
            if (_loadFailure != null) throw new InvalidOperationException("Native service configuration failed; services remain unavailable.", _loadFailure);
            if (_effectiveConfiguration != null) return _effectiveConfiguration;
            if (!source.NativeConfigurationRequired) return source;
            try
            {
                if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer)
                    throw new InvalidOperationException("Required native service configuration supports Android and iOS players only.");
                string json = ReadPackagedFile();
                _effectiveConfiguration = CreateValidatedRuntimeCopy(source, json, Application.identifier, Application.cloudProjectId);
                YoFaGameServicesProjectConfiguration.CacheLoadedAsset(_effectiveConfiguration);
                YoFaGamesNativeConfigurationDocument document = JsonUtility.FromJson<YoFaGamesNativeConfigurationDocument>(json);
                string fingerprint;
                using (SHA256 hash = SHA256.Create()) fingerprint = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-", "").ToLowerInvariant();
                Debug.Log("[YOFA_NATIVE_CONFIG] state=applied schema=1 revision=" + document.revision + " sha256=" + fingerprint + " cloud_binding_matches=true");
                return _effectiveConfiguration;
            }
            catch (Exception exception)
            {
                _loadFailure = exception;
                Debug.LogError("[YOFA_NATIVE_CONFIG] state=failed services_blocked=true reason=" + exception.Message);
                throw new InvalidOperationException("Native service configuration could not be applied.", exception);
            }
        }

        public static YoFaGamesNativeConfigurationDocument CreateDocument(YoFaGameServicesProjectConfiguration source, string applicationIdentifier, string remoteConfigEnvironmentId)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            YoFaGamesNativeConfigurationDocument document = new YoFaGamesNativeConfigurationDocument
            {
                schemaVersion = SchemaVersion,
                revision = "initial",
                expectedUnityCloudProjectId = source.UnityCloudProjectId,
                expectedApplicationIdentifier = applicationIdentifier,
                gameName = source.GameName,
                environmentName = source.UnityEnvironmentName,
                remoteConfigEnvironmentId = remoteConfigEnvironmentId,
                levelPlayIOSAppKey = source.ChannelConfiguration.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, "iOS App Key"),
                levelPlayAndroidAppKey = source.ChannelConfiguration.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, "Android App Key"),
                products = new List<YoFaGamesNativeProductMapping>(),
                adsPlacements = new List<YoFaGamesNativeAdsMapping>(),
                analyticsEvents = new List<string>(source.AnalyticsEvents)
            };
            foreach (YoFaGameServicesInAppPurchaseProductConfiguration product in source.InAppPurchaseProducts)
                document.products.Add(new YoFaGamesNativeProductMapping { productId = product.ProductId, appleProductId = product.AppleProductId, googlePlayProductId = product.GooglePlayProductId });
            foreach (YoFaGameServicesAdsPlacementConfiguration placement in source.AdsPlacements)
                document.adsPlacements.Add(new YoFaGamesNativeAdsMapping { placementId = placement.PlacementId, appleUnitId = placement.ApplePlacementId, googlePlayUnitId = placement.GooglePlayPlacementId });
            return document;
        }

        /// <summary>Validates atomically and returns an isolated copy; failure never changes the source asset.</summary>
        public static YoFaGameServicesProjectConfiguration CreateValidatedRuntimeCopy(YoFaGameServicesProjectConfiguration source, string json, string applicationIdentifier, string compiledCloudProjectId)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(json) || Encoding.UTF8.GetByteCount(json) > MaximumBytes) throw new InvalidOperationException("Native configuration is empty or exceeds 128 KiB.");
            RejectUnknownKeys(json);
            YoFaGamesNativeConfigurationDocument document = JsonUtility.FromJson<YoFaGamesNativeConfigurationDocument>(json);
            ValidateDocument(source, document, applicationIdentifier, compiledCloudProjectId);
            YoFaGameServicesProjectConfiguration copy = UnityEngine.Object.Instantiate(source);
            // OnEnable registers newly loaded SOs. Keep the source registered until validation commits the copy.
            YoFaGameServicesProjectConfiguration.CacheLoadedAsset(source);
            try
            {
                copy.ApplyNativeValues(document);
                IReadOnlyList<string> errors = copy.ValidatePortableStructure();
                if (errors.Count != 0) throw new InvalidOperationException("Native service values are invalid: " + string.Join("; ", errors));
                return copy;
            }
            catch
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
                else UnityEngine.Object.DestroyImmediate(copy);
                throw;
            }
        }

        private static void ValidateDocument(YoFaGameServicesProjectConfiguration source, YoFaGamesNativeConfigurationDocument document, string applicationIdentifier, string compiledCloudProjectId)
        {
            if (document == null || document.schemaVersion != SchemaVersion) throw new InvalidOperationException("Native configuration schemaVersion must be 1.");
            if (string.IsNullOrWhiteSpace(document.revision) || !Regex.IsMatch(document.revision, @"\A[a-zA-Z0-9._-]{1,64}\z")) throw new InvalidOperationException("Native configuration revision must be a short alphanumeric label.");
            Guid cloudId;
            if (!Guid.TryParseExact(document.expectedUnityCloudProjectId, "D", out cloudId)
                || !string.Equals(document.expectedUnityCloudProjectId, source.UnityCloudProjectId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(document.expectedUnityCloudProjectId, compiledCloudProjectId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Native configuration cannot change the compiled Unity Cloud Project ID. Relink and re-export in Unity.");
            if (string.IsNullOrWhiteSpace(applicationIdentifier) || document.expectedApplicationIdentifier != applicationIdentifier)
                throw new InvalidOperationException("Native expectedApplicationIdentifier must match the installed application's package or bundle ID.");
            if (string.IsNullOrWhiteSpace(document.gameName)) throw new InvalidOperationException("Native gameName is required.");
            if (string.IsNullOrWhiteSpace(document.environmentName) || !Regex.IsMatch(document.environmentName, @"\A[a-zA-Z0-9_-]{1,64}\z")) throw new InvalidOperationException("Native environmentName is required and must name an existing Unity environment.");
            Guid environmentId;
            if (document.remoteConfigEnvironmentId == null || (document.remoteConfigEnvironmentId.Length != 0 && !Guid.TryParseExact(document.remoteConfigEnvironmentId, "D", out environmentId)))
                throw new InvalidOperationException("Native remoteConfigEnvironmentId must be empty or a standard GUID.");
            if (document.levelPlayIOSAppKey == null || document.levelPlayAndroidAppKey == null) throw new InvalidOperationException("Both LevelPlay app-key fields must be present; use an empty string for an unused platform.");
            if (document.products == null || document.products.Count != source.InAppPurchaseProducts.Count) throw new InvalidOperationException("Native product rows must preserve the compiled catalog count and order.");
            for (int index = 0; index < document.products.Count; index++)
            {
                YoFaGamesNativeProductMapping row = document.products[index];
                if (row == null || row.productId != source.InAppPurchaseProducts[index].ProductId) throw new InvalidOperationException("Native caller productId and row order are immutable.");
                if (!YoFaGameServicesProductId.IsCanonical(row.appleProductId) || !YoFaGameServicesProductId.IsCanonical(row.googlePlayProductId)) throw new InvalidOperationException("Native store SKUs must use lowercase reverse-domain IDs.");
            }
            if (document.adsPlacements == null || document.adsPlacements.Count != source.AdsPlacements.Count) throw new InvalidOperationException("Native ad rows must preserve the compiled catalog count and order.");
            for (int index = 0; index < document.adsPlacements.Count; index++)
            {
                YoFaGamesNativeAdsMapping row = document.adsPlacements[index];
                if (row == null || row.placementId != source.AdsPlacements[index].PlacementId || row.appleUnitId == null || row.googlePlayUnitId == null)
                    throw new InvalidOperationException("Native logical placementId and row order are immutable; both platform unit fields must be present.");
            }
            if (document.analyticsEvents == null || document.analyticsEvents.Count != source.AnalyticsEvents.Count) throw new InvalidOperationException("Native analyticsEvents must preserve the compiled catalog count.");
            foreach (string eventName in document.analyticsEvents)
                if (string.IsNullOrWhiteSpace(eventName)) throw new InvalidOperationException("Native Analytics event names cannot be blank.");
        }

        private static void RejectUnknownKeys(string json)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal)
            {
                "schemaVersion", "revision", "expectedUnityCloudProjectId", "expectedApplicationIdentifier", "gameName", "environmentName",
                "remoteConfigEnvironmentId", "levelPlayIOSAppKey", "levelPlayAndroidAppKey", "products", "adsPlacements", "analyticsEvents",
                "productId", "appleProductId", "googlePlayProductId", "placementId", "appleUnitId", "googlePlayUnitId"
            };
            // Inspect JSON string tokens rather than matching quoted substrings inside values.
            for (int cursor = 0; cursor < json.Length; cursor++)
            {
                if (json[cursor] != '"') continue;
                int start = ++cursor;
                while (cursor < json.Length && json[cursor] != '"')
                {
                    if (json[cursor] == '\\') cursor++;
                    cursor++;
                }
                if (cursor >= json.Length) throw new InvalidOperationException("Native configuration contains an unterminated string.");
                string token = json.Substring(start, cursor - start);
                int next = cursor + 1;
                while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                if (next < json.Length && json[next] == ':' && !keys.Contains(token)) throw new InvalidOperationException("Unsupported native configuration field: " + token);
            }
        }

        private static string ReadPackagedFile()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject assets = activity.Call<AndroidJavaObject>("getAssets"))
            using (AndroidJavaObject input = assets.Call<AndroidJavaObject>("open", FileName))
            using (AndroidJavaObject scanner = new AndroidJavaObject("java.util.Scanner", input, "UTF-8"))
            {
                try
                {
                    if (input.Call<int>("available") > MaximumBytes) throw new InvalidOperationException("Native configuration exceeds 128 KiB.");
                    scanner.Call<AndroidJavaObject>("useDelimiter", "\\A").Dispose();
                    return scanner.Call<bool>("hasNext") ? scanner.Call<string>("next") : string.Empty;
                }
                finally { scanner.Call("close"); }
            }
#else
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!File.Exists(path)) throw new FileNotFoundException("Required native service configuration is missing.");
            if (new FileInfo(path).Length > MaximumBytes) throw new InvalidOperationException("Native configuration exceeds 128 KiB.");
            return File.ReadAllText(path, Encoding.UTF8);
#endif
        }
    }
}
