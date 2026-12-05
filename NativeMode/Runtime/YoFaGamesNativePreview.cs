using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YoFaGames.Native
{
    // The Editor and both unchanged exported adapters explicitly request this same process-local preview.
    internal sealed class YoFaGamesNativePreview
    {
        private readonly Dictionary<string, YoFaGamesNativeData> saves = new Dictionary<string, YoFaGamesNativeData>();
        [Serializable] private sealed class Product { public string productId; public string displayName; public string displayPrice; }
        [Serializable] private sealed class Transaction { public string productId; public string transactionId; }
        private readonly Dictionary<string, Transaction> purchases = new Dictionary<string, Transaction>();
        private string userId;

        internal YoFaGamesNativeResult Run(string id, string operation, YoFaGamesNativeArguments args)
        {
            YoFaGamesNativeData data = new YoFaGamesNativeData();
            string error = null;
            switch (operation)
            {
                case "purchase":
                    data.productId = args.productId;
                    data.transactionId = "preview-" + id;
                    purchases.Add(data.transactionId, new Transaction { productId = args.productId, transactionId = data.transactionId });
                    break;
                case "refreshStore":
                    IEnumerable<string> products = (args.productIds ?? Array.Empty<string>()).Distinct().Select(sku =>
                        JsonUtility.ToJson(new Product { productId = sku, displayName = sku, displayPrice = "" }));
                    data.productsJson = "[" + string.Join(",", products) + "]";
                    data.transactionsJson = "[" + string.Join(",", purchases.Values.Select(row => JsonUtility.ToJson(row))) + "]";
                    break;
                case "finishPurchase":
                    if (!purchases.TryGetValue(args.transactionId, out Transaction order) || order.productId != args.productId) error = "No matching preview transaction.";
                    else { purchases.Remove(args.transactionId); data.productId = order.productId; data.transactionId = order.transactionId; }
                    break;
                case "login":
                    if (args.intent == "existingOnly" && userId == null) error = "No existing preview session.";
                    else data.userId = userId = userId ?? "preview-player";
                    break;
                case "resumeSession":
                    data.userId = userId;
                    if (userId == null) error = "No existing preview session.";
                    break;
                case "signOut": userId = null; break;
                case "deleteAccount":
                    if (userId != args.expectedUserId) error = "The current preview account does not match.";
                    else { userId = null; saves.Clear(); }
                    break;
                case "loadAd": data.placementId = args.placementId; break;
                case "showAd":
                    data.placementId = args.placementId;
                    data.rewarded = args.format == "rewarded";
                    break;
                case "save":
                    saves.TryGetValue(args.slotId, out YoFaGamesNativeData previous);
                    if (!string.IsNullOrEmpty(args.expectedRevision) && previous?.revision != args.expectedRevision) error = "Save revision conflict.";
                    else
                    {
                        data.slotId = args.slotId;
                        data.revision = id;
                        saves[args.slotId] = new YoFaGamesNativeData { slotId = args.slotId, revision = id, dataBase64 = args.dataBase64 };
                    }
                    break;
                case "load":
                    if (!saves.TryGetValue(args.slotId, out YoFaGamesNativeData saved)) error = "Preview save slot not found.";
                    else { data.slotId = saved.slotId; data.dataBase64 = saved.dataBase64; data.revision = saved.revision; }
                    break;
                case "deleteSave": saves.Remove(args.slotId); break;
                case "fetchConfig": data.valuesJson = args.defaultsJson; data.configSource = "defaults"; break;
                case "setAnalyticsConsent": case "initializeAnalytics": case "track": case "flushAnalytics":
                case "requestAnalyticsDeletion": case "reportCrash": break;
                default: error = "Unknown Native mode operation: " + operation; break;
            }
            return new YoFaGamesNativeResult(id, operation, error == null ? YoFaGamesNativeStatus.Succeeded : YoFaGamesNativeStatus.Failed, true, error, data);
        }
    }
}
