using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;

[assembly: InternalsVisibleTo("YoFaGames.Native.Tests.Editor")]

namespace YoFaGames.Native
{
    /// <summary>Call from the Unity main thread. Each task belongs to one explicit game action.</summary>
    public static class YoFaGamesNative
    {
        internal static YoFaGamesNativeClient Client { get; private set; } = new YoFaGamesNativeClient(YoFaGamesNativePlatform.Dispatch);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetSession()
        {
            YoFaGamesNativeClient previous = Client;
            Client = new YoFaGamesNativeClient(YoFaGamesNativePlatform.Dispatch);
            previous.Close();
        }

        public static Task<YoFaGamesNativeResult> YoFaPurchase(string productId) =>
            Client.Call("purchase", new YoFaGamesNativeArguments { productId = Required(productId, nameof(productId)) });

        public static Task<YoFaGamesNativeResult> YoFaRefreshStore(params string[] productIds)
        {
            string[] catalog = productIds == null ? Array.Empty<string>() : Array.ConvertAll(productIds, product => Required(product, nameof(productIds)));
            return Client.Call("refreshStore", new YoFaGamesNativeArguments { productIds = catalog });
        }

        public static Task<YoFaGamesNativeResult> YoFaFinishPurchase(string productId, string transactionId) =>
            Client.Call("finishPurchase", new YoFaGamesNativeArguments { productId = Required(productId, nameof(productId)), transactionId = Required(transactionId, nameof(transactionId)) });

        public static Task<YoFaGamesNativeResult> YoFaLogin(string provider = "platform", string intent = "signInOrCreate")
        {
            if (intent != "existingOnly" && intent != "signInOrCreate") throw new ArgumentException("Use existingOnly or signInOrCreate.", nameof(intent));
            return Client.Call("login", new YoFaGamesNativeArguments { provider = Required(provider, nameof(provider)), intent = intent });
        }

        public static Task<YoFaGamesNativeResult> YoFaResumeSession() => Client.Call("resumeSession");

        public static Task<YoFaGamesNativeResult> YoFaSignOut() => Client.Call("signOut");

        public static Task<YoFaGamesNativeResult> YoFaDeleteAccount(string expectedUserId) =>
            Client.Call("deleteAccount", new YoFaGamesNativeArguments { expectedUserId = Required(expectedUserId, nameof(expectedUserId)) });

        public static Task<YoFaGamesNativeResult> YoFaSetAnalyticsConsent(bool granted) =>
            Client.Call("setAnalyticsConsent", new YoFaGamesNativeArguments { consent = granted });

        public static Task<YoFaGamesNativeResult> YoFaInitializeAnalytics() => Client.Call("initializeAnalytics");

        public static Task<YoFaGamesNativeResult> YoFaTrack(string eventName, string parametersJson = "{}") =>
            Client.Call("track", new YoFaGamesNativeArguments { eventName = Required(eventName, nameof(eventName)), parametersJson = Required(parametersJson, nameof(parametersJson)) });

        public static Task<YoFaGamesNativeResult> YoFaFlushAnalytics() => Client.Call("flushAnalytics");

        public static Task<YoFaGamesNativeResult> YoFaRequestAnalyticsDeletion() => Client.Call("requestAnalyticsDeletion");

        public static Task<YoFaGamesNativeResult> YoFaShowAd(string placementId, string format = "rewarded") =>
            Client.Call("showAd", new YoFaGamesNativeArguments { placementId = Required(placementId, nameof(placementId)), format = Required(format, nameof(format)) });

        public static Task<YoFaGamesNativeResult> YoFaLoadAd(string placementId, string format = "rewarded") =>
            Client.Call("loadAd", new YoFaGamesNativeArguments { placementId = Required(placementId, nameof(placementId)), format = Required(format, nameof(format)) });

        public static Task<YoFaGamesNativeResult> YoFaSave(string slotId, byte[] data, string expectedRevision = null) =>
            Client.Call("save", new YoFaGamesNativeArguments { slotId = Required(slotId, nameof(slotId)), dataBase64 = Convert.ToBase64String(data), expectedRevision = expectedRevision });

        public static Task<YoFaGamesNativeResult> YoFaLoad(string slotId) =>
            Client.Call("load", new YoFaGamesNativeArguments { slotId = Required(slotId, nameof(slotId)) });

        public static Task<YoFaGamesNativeResult> YoFaDeleteSave(string slotId) =>
            Client.Call("deleteSave", new YoFaGamesNativeArguments { slotId = Required(slotId, nameof(slotId)) });

        public static Task<YoFaGamesNativeResult> YoFaFetchConfig(string defaultsJson = "{}", string attributesJson = "{}") =>
            Client.Call("fetchConfig", new YoFaGamesNativeArguments { defaultsJson = Required(defaultsJson, nameof(defaultsJson)), attributesJson = Required(attributesJson, nameof(attributesJson)) });

        public static Task<YoFaGamesNativeResult> YoFaReportCrash(string message, string stackTrace = "") =>
            Client.Call("reportCrash", new YoFaGamesNativeArguments { message = Required(message, nameof(message)), stackTrace = stackTrace });

        private static string Required(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A nonempty value is required.", name);
            return value;
        }
    }

    [Serializable]
    internal sealed class YoFaGamesNativeArguments
    {
        public string[] productIds;
        public string productId, transactionId, provider, intent, expectedUserId, eventName, parametersJson;
        public string placementId, format, slotId, dataBase64, expectedRevision, defaultsJson, attributesJson;
        public string message, stackTrace;
        public bool consent;
    }

    [Serializable]
    public sealed class YoFaGamesNativeData
    {
        public string productId, transactionId, receipt, productsJson, transactionsJson, walletJson;
        public string userId, placementId, slotId, dataBase64, revision, valuesJson, configSource;
        public bool rewarded;
    }

    public enum YoFaGamesNativeStatus { Succeeded, Failed, Cancelled, Pending }

    public sealed class YoFaGamesNativeResult
    {
        public string RequestId { get; }
        public string Operation { get; }
        public YoFaGamesNativeStatus Status { get; }
        public bool Succeeded => Status == YoFaGamesNativeStatus.Succeeded;
        public bool IsPlaceholder { get; }
        public string Message { get; }
        public YoFaGamesNativeData Data { get; }

        internal YoFaGamesNativeResult(string id, string operation, YoFaGamesNativeStatus status, bool placeholder, string message, YoFaGamesNativeData data = null)
        {
            RequestId = id;
            Operation = operation;
            Status = status;
            IsPlaceholder = placeholder;
            Message = message ?? "";
            Data = data ?? new YoFaGamesNativeData();
        }
    }
}
