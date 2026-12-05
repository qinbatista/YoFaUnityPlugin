package com.yofagames.nativebridge;

import android.app.Activity;
import com.google.android.gms.ads.AdError;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.FullScreenContentCallback;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.gms.ads.rewarded.RewardedAd;
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback;
import org.json.JSONObject;

/** Call after ads consent. Google-served rewards are reported on dismissal after the earned callback. */
public final class YoFaAdMobRewarded {
    private RewardedAd loaded;

    public boolean handle(Activity activity, String operation, String argumentsJson, String unitId, YoFaNativeBridge.Reply reply) throws Exception {
        boolean show = operation.equals("showAd");
        if (!show && !operation.equals("loadAd")) return false;
        JSONObject args = new JSONObject(argumentsJson);
        if (!args.getString("format").equals("rewarded") || unitId == null || unitId.isEmpty()) { reply.failure("Configure a rewarded ad unit."); return true; }
        String placement = JSONObject.quote(args.getString("placementId"));
        if (show && loaded != null && loaded.getAdUnitId().equals(unitId)) {
            present(activity, loaded, placement, reply);
            return true;
        }
        MobileAds.initialize(activity, status -> activity.runOnUiThread(() ->
            RewardedAd.load(activity, unitId, new AdRequest.Builder().build(), new RewardedAdLoadCallback() {
                @Override public void onAdFailedToLoad(LoadAdError error) { reply.failure(error.getMessage()); }
                @Override public void onAdLoaded(RewardedAd ad) {
                    if (show) present(activity, ad, placement, reply);
                    else { loaded = ad; reply.success("{\"placementId\":" + placement + ",\"rewarded\":false}"); }
                }
            })));
        return true;
    }

    private void present(Activity activity, RewardedAd ad, String placement, YoFaNativeBridge.Reply reply) {
        loaded = null;
        final class Presentation extends FullScreenContentCallback {
            boolean earned;
            @Override public void onAdFailedToShowFullScreenContent(AdError error) { reply.failure(error.getMessage()); }
            @Override public void onAdDismissedFullScreenContent() {
                reply.success("{\"placementId\":" + placement + ",\"rewarded\":" + earned + "}");
            }
        }
        Presentation presentation = new Presentation();
        ad.setFullScreenContentCallback(presentation);
        ad.show(activity, reward -> presentation.earned = true);
    }
}
