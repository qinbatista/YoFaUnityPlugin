using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace YoFaGames.Native
{
    internal sealed class YoFaGamesNativeClient
    {
        private sealed class Request
        {
            internal readonly TaskCompletionSource<YoFaGamesNativeResult> Completion = new TaskCompletionSource<YoFaGamesNativeResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal readonly SynchronizationContext Context = SynchronizationContext.Current;
            internal readonly int ThreadId = Thread.CurrentThread.ManagedThreadId;
            internal string Operation;
            internal string ExclusiveGroup;
            internal YoFaGamesNativeArguments Arguments;
            internal int ConsentVersion;
        }

        private readonly Action<string, string, string> dispatch;
        private readonly int mainThread = Thread.CurrentThread.ManagedThreadId;
        private readonly ConcurrentDictionary<string, Request> requests = new ConcurrentDictionary<string, Request>();
        private readonly HashSet<string> busy = new HashSet<string>();
        private readonly YoFaGamesNativePreview preview = new YoFaGamesNativePreview();
        private bool hasConsent;
        private bool analyticsReady;
        private int consentVersion;

        internal YoFaGamesNativeClient(Action<string, string, string> dispatch) { this.dispatch = dispatch; }

        internal Task<YoFaGamesNativeResult> Call(string operation, YoFaGamesNativeArguments arguments = null)
        {
            arguments = arguments ?? new YoFaGamesNativeArguments();
            string id = Guid.NewGuid().ToString("N");
            if (SynchronizationContext.Current == null || Thread.CurrentThread.ManagedThreadId != mainThread)
                return Task.FromResult(Failed(id, operation, "Call the Native SDK from the Unity main thread."));
            if (operation == "setAnalyticsConsent" || operation == "requestAnalyticsDeletion")
            {
                consentVersion++;
                if (operation == "requestAnalyticsDeletion" || !arguments.consent)
                {
                    hasConsent = false;
                    analyticsReady = false;
                }
            }
            if ((operation == "initializeAnalytics" || operation == "track" || operation == "flushAnalytics") && !hasConsent)
                return Task.FromResult(Failed(id, operation, "Analytics consent is required."));
            if ((operation == "track" || operation == "flushAnalytics") && !analyticsReady)
                return Task.FromResult(Failed(id, operation, "Initialize analytics first."));

            string group = ExclusiveGroup(operation);
            if (group != null && !busy.Add(group)) return Task.FromResult(Failed(id, operation, "Another " + group + " operation is in progress."));
            Request request = new Request { Operation = operation, ExclusiveGroup = group, Arguments = arguments, ConsentVersion = consentVersion };
            requests[id] = request;
            try { dispatch(id, operation, JsonUtility.ToJson(arguments)); }
            catch (Exception error) { Complete(id, "failure", "{}", error.Message); }
            return request.Completion.Task;
        }

        // Native SDKs may complete on any thread. Unity serialization, game state and task delivery belong to the calling Unity thread.
        internal void Receive(string id, string status, string json, string message)
        {
            if (id == null || !requests.TryGetValue(id, out Request request)) return;
            if (request.ThreadId == Thread.CurrentThread.ManagedThreadId) Complete(id, status, json, message);
            else request.Context.Post(ignored => Complete(id, status, json, message), null);
        }

        private void Complete(string id, string status, string json, string message)
        {
            if (!requests.TryRemove(id, out Request request)) return;
            if (request.ExclusiveGroup != null) busy.Remove(request.ExclusiveGroup);
            string operation = request.Operation;
            YoFaGamesNativeResult result;
            try
            {
                switch (status)
                {
                    case "placeholder": result = preview.Run(id, operation, request.Arguments); break;
                    case "success":
                        YoFaGamesNativeData data = JsonUtility.FromJson<YoFaGamesNativeData>(json);
                        string error = ValidateData(operation, request.Arguments, data);
                        result = error == null ? new YoFaGamesNativeResult(id, operation, YoFaGamesNativeStatus.Succeeded, false, message, data) : Failed(id, operation, error);
                        break;
                    case "cancelled": result = new YoFaGamesNativeResult(id, operation, YoFaGamesNativeStatus.Cancelled, false, message); break;
                    case "pending": result = new YoFaGamesNativeResult(id, operation, YoFaGamesNativeStatus.Pending, false, message); break;
                    case "failure": result = Failed(id, operation, message); break;
                    default: result = Failed(id, operation, "Unknown native reply status: " + status); break;
                }
            }
            catch (Exception error) { result = Failed(id, operation, error.Message); }
            if (result.Succeeded && request.ConsentVersion == consentVersion)
            {
                if (operation == "setAnalyticsConsent") hasConsent = request.Arguments.consent;
                if (operation == "initializeAnalytics") analyticsReady = hasConsent;
            }
            request.Completion.SetResult(result);
        }

        private static string ValidateData(string operation, YoFaGamesNativeArguments arguments, YoFaGamesNativeData data)
        {
            if (data == null) return "The native reply requires a JSON object.";
            switch (operation)
            {
                case "purchase":
                    if (data.productId != arguments.productId || string.IsNullOrEmpty(data.transactionId)) return "Purchase requires the requested product and a transaction ID.";
                    break;
                case "finishPurchase":
                    if (data.productId != arguments.productId || data.transactionId != arguments.transactionId) return "Settlement belongs to a different product or transaction.";
                    break;
                case "login":
                case "resumeSession":
                    if (string.IsNullOrEmpty(data.userId)) return "The native account has no user ID.";
                    break;
                case "showAd":
                    if (data.placementId != arguments.placementId || (data.rewarded && arguments.format != "rewarded")) return "Unexpected ad placement or reward.";
                    break;
                case "loadAd":
                    if (data.placementId != arguments.placementId || data.rewarded) return "An ad load must match the placement and cannot earn a reward.";
                    break;
                case "save":
                    if (data.slotId != arguments.slotId || string.IsNullOrEmpty(data.revision)) return "A saved slot requires a matching ID and revision.";
                    break;
                case "load":
                    if (data.slotId != arguments.slotId || data.dataBase64 == null) return "The native save payload is missing or belongs to another slot.";
                    Convert.FromBase64String(data.dataBase64);
                    break;
                case "fetchConfig":
                    if (string.IsNullOrEmpty(data.valuesJson)) return "The native configuration reply has no values.";
                    break;
            }
            return null;
        }

        private static string ExclusiveGroup(string operation)
        {
            switch (operation)
            {
                case "purchase": case "refreshStore": case "finishPurchase": return "store";
                case "login": case "resumeSession": case "signOut": case "deleteAccount": return "account";
                case "showAd": case "loadAd": return "ad";
                default: return null;
            }
        }

        internal void Close()
        {
            foreach (string id in requests.Keys) Complete(id, "failure", "{}", "The game session ended.");
        }

        private static YoFaGamesNativeResult Failed(string id, string operation, string message) =>
            new YoFaGamesNativeResult(id, operation, YoFaGamesNativeStatus.Failed, false, message);
    }
}
