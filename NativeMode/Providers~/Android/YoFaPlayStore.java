package com.yofagames.nativebridge;

import android.app.Activity;
import com.android.billingclient.api.*;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Google Play Billing 8.3 one-time consumables. The game calls finishPurchase only after durable server fulfillment. */
public final class YoFaPlayStore {
    private final Activity activity;
    private final String operation;
    private final JSONObject args;
    private final YoFaNativeBridge.Reply reply;
    private final BillingClient client;
    private volatile JSONObject checkoutProduct;
    private volatile boolean finished;

    public static boolean handle(Activity activity, String operation, String argumentsJson, YoFaNativeBridge.Reply reply) throws JSONException {
        if (!operation.equals("refreshStore") && !operation.equals("purchase") && !operation.equals("finishPurchase")) return false;
        new YoFaPlayStore(activity, operation, new JSONObject(argumentsJson), reply).connect();
        return true;
    }

    private YoFaPlayStore(Activity activity, String operation, JSONObject args, YoFaNativeBridge.Reply reply) {
        this.activity = activity;
        this.operation = operation;
        this.args = args;
        this.reply = reply;
        client = BillingClient.newBuilder(activity).setListener(this::purchasesUpdated)
            .enablePendingPurchases(PendingPurchasesParams.newBuilder().enableOneTimeProducts().build()).build();
    }

    private void connect() {
        client.startConnection(new BillingClientStateListener() {
            public void onBillingSetupFinished(BillingResult result) {
                if (!ok(result)) return;
                if (operation.equals("finishPurchase")) ownedPurchases(null);
                else queryProducts();
            }
            public void onBillingServiceDisconnected() { end("failure", "Google Play Billing disconnected."); }
        });
    }

    private void queryProducts() {
        List<QueryProductDetailsParams.Product> products = new ArrayList<>();
        JSONArray ids = args.optJSONArray("productIds");
        if (operation.equals("purchase")) ids = new JSONArray().put(args.optString("productId"));
        for (int i = 0; ids != null && i < ids.length(); i++)
            products.add(QueryProductDetailsParams.Product.newBuilder().setProductId(ids.optString(i)).setProductType(BillingClient.ProductType.INAPP).build());
        if (products.isEmpty()) { ownedPurchases(new JSONArray()); return; }
        client.queryProductDetailsAsync(QueryProductDetailsParams.newBuilder().setProductList(products).build(), (result, response) -> {
            if (!ok(result)) return;
            JSONArray rows = new JSONArray();
            for (ProductDetails product : response.getProductDetailsList()) {
                ProductDetails.OneTimePurchaseOfferDetails offer = product.getOneTimePurchaseOfferDetails();
                if (offer == null) continue;
                JSONObject row;
                try { row = productRow(product, offer); }
                catch (JSONException error) { end("failure", error.toString()); return; }
                if (operation.equals("purchase") && product.getProductId().equals(args.optString("productId"))) {
                    checkoutProduct = row;
                    BillingFlowParams.ProductDetailsParams.Builder item = BillingFlowParams.ProductDetailsParams.newBuilder().setProductDetails(product);
                    if (offer.getOfferToken() != null) item.setOfferToken(offer.getOfferToken());
                    BillingFlowParams flow = BillingFlowParams.newBuilder().setProductDetailsParamsList(Collections.singletonList(item.build())).build();
                    activity.runOnUiThread(() -> { if (!finished) ok(client.launchBillingFlow(activity, flow)); });
                    return;
                }
                rows.put(row);
            }
            if (operation.equals("purchase")) end("failure", "No eligible offer for the requested product.");
            else ownedPurchases(rows);
        });
    }

    private void ownedPurchases(JSONArray products) {
        client.queryPurchasesAsync(QueryPurchasesParams.newBuilder().setProductType(BillingClient.ProductType.INAPP).build(), (result, purchases) -> {
            if (!ok(result)) return;
            JSONArray transactions = new JSONArray();
            try {
                for (Purchase purchase : purchases) {
                    if (purchase.getPurchaseState() != Purchase.PurchaseState.PURCHASED) continue;
                    if (operation.equals("finishPurchase") && purchase.getProducts().contains(args.optString("productId")) && purchase.getPurchaseToken().equals(args.optString("transactionId"))) {
                        client.consumeAsync(ConsumeParams.newBuilder().setPurchaseToken(purchase.getPurchaseToken()).build(), (consumed, token) -> {
                            if (!ok(consumed)) return;
                            if (!purchase.getPurchaseToken().equals(token)) { end("failure", "Consumed token differs from the requested transaction."); return; }
                            try { end("success", transaction(purchase, args.optString("productId")).toString()); }
                            catch (JSONException error) { end("failure", error.toString()); }
                        });
                        return;
                    }
                    for (String sku : purchase.getProducts()) transactions.put(proofRow(purchase, sku));
                }
                if (operation.equals("finishPurchase")) end("failure", "No matching purchased consumable.");
                else end("success", new JSONObject().put("productsJson", products.toString()).put("transactionsJson", transactions.toString()).toString());
            } catch (JSONException error) { end("failure", error.toString()); }
        });
    }

    private void purchasesUpdated(BillingResult result, List<Purchase> purchases) {
        if (!operation.equals("purchase") || !ok(result)) return;
        String sku = args.optString("productId");
        if (purchases != null) for (Purchase purchase : purchases) {
            if (!purchase.getProducts().contains(sku)) continue;
            if (purchase.getPurchaseState() == Purchase.PurchaseState.PENDING) end("pending", "Waiting for payment.");
            else if (purchase.getPurchaseState() == Purchase.PurchaseState.PURCHASED) {
                try { end("success", purchased(purchase, sku, checkoutProduct).toString()); }
                catch (JSONException error) { end("failure", error.toString()); }
            } else end("failure", "Unrecognized purchase state.");
            return;
        }
        end("failure", "No purchase for the requested SKU. Refresh the store to reconcile.");
    }

    private static JSONObject productRow(ProductDetails product, ProductDetails.OneTimePurchaseOfferDetails offer) throws JSONException {
        return new JSONObject().put("productId", product.getProductId()).put("displayName", product.getName())
            .put("displayPrice", offer.getFormattedPrice()).put("currencyCode", offer.getPriceCurrencyCode())
            .put("price", java.math.BigDecimal.valueOf(offer.getPriceAmountMicros(), 6).toPlainString());
    }

    private static JSONObject transaction(Purchase purchase, String sku) throws JSONException {
        return new JSONObject().put("productId", sku).put("transactionId", purchase.getPurchaseToken())
            .put("receipt", purchase.getOriginalJson());
    }

    private static JSONObject proofRow(Purchase purchase, String sku) throws JSONException {
        return transaction(purchase, sku).put("purchaseDataSignature", purchase.getSignature());
    }

    private static JSONObject purchased(Purchase purchase, String sku, JSONObject product) throws JSONException {
        return transaction(purchase, sku).put("transactionsJson", new JSONArray().put(proofRow(purchase, sku)).toString())
            .put("productsJson", (product == null ? new JSONArray() : new JSONArray().put(product)).toString());
    }

    private boolean ok(BillingResult result) {
        if (finished) return false;
        int code = result.getResponseCode();
        if (code == BillingClient.BillingResponseCode.OK) return true;
        end(code == BillingClient.BillingResponseCode.USER_CANCELED ? "cancelled" : "failure", code + ": " + result.getDebugMessage());
        return false;
    }

    private synchronized void end(String status, String value) {
        if (finished) return;
        finished = true;
        client.endConnection();
        switch (status) {
            case "success": reply.success(value); break;
            case "pending": reply.pending(value); break;
            case "cancelled": reply.cancelled(value); break;
            default: reply.failure(value);
        }
    }
}
