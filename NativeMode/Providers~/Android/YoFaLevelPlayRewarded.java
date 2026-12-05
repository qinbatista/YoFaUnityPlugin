package com.yofagames.nativebridge;

import android.app.Activity;
import com.unity3d.mediation.*;
import com.unity3d.mediation.rewarded.*;
import org.json.JSONObject;

/** Keep one instance in the exported adapter. The app resolves its logical placement to a platform ad unit. */
public final class YoFaLevelPlayRewarded {
    private String initializedKey;
    private LevelPlayRewardedAd loaded;

    public boolean handle(Activity activity, String operation, String argumentsJson, String appKey, String unitId,
                          String networkPlacement, YoFaNativeBridge.Reply reply) throws Exception {
        boolean show = operation.equals("showAd");
        if (!show && !operation.equals("loadAd")) return false;
        JSONObject args = new JSONObject(argumentsJson);
        if (!args.getString("format").equals("rewarded") || appKey == null || appKey.isEmpty() || unitId == null || unitId.isEmpty()) {
            reply.failure("Configure the LevelPlay app key and rewarded ad unit.");
            return true;
        }
        String placement = JSONObject.quote(args.getString("placementId"));
        Runnable start = () -> start(activity, show, unitId, networkPlacement, placement, reply);
        if (appKey.equals(initializedKey)) start.run();
        else if (initializedKey != null) reply.failure("The LevelPlay app key changed during this session.");
        else LevelPlay.init(activity, new LevelPlayInitRequest.Builder(appKey).build(), new LevelPlayInitListener() {
            public void onInitFailed(LevelPlayInitError error) { reply.failure(error.toString()); }
            public void onInitSuccess(LevelPlayConfiguration config) {
                activity.runOnUiThread(() -> { initializedKey = appKey; start.run(); });
            }
        });
        return true;
    }

    private void start(Activity activity, boolean show, String unitId, String networkPlacement, String placement,
                       YoFaNativeBridge.Reply reply) {
        boolean ready = loaded != null && loaded.getAdUnitId().equals(unitId) && loaded.isAdReady();
        LevelPlayRewardedAd ad = ready ? loaded : new LevelPlayRewardedAd(unitId);
        loaded = ad;
        Runnable present = () -> {
            if (networkPlacement == null || networkPlacement.isEmpty()) ad.showAd(activity);
            else ad.showAd(activity, networkPlacement);
        };
        final class Listener implements LevelPlayRewardedAdListener {
            boolean earned;
            public void onAdLoaded(LevelPlayAdInfo info) {
                if (show) present.run();
                else reply.success("{\"placementId\":" + placement + ",\"rewarded\":false}");
            }
            public void onAdLoadFailed(LevelPlayAdError error) { reply.failure(error.toString()); }
            public void onAdDisplayed(LevelPlayAdInfo info) {}
            public void onAdRewarded(LevelPlayReward reward, LevelPlayAdInfo info) { earned = true; }
            public void onAdDisplayFailed(LevelPlayAdError error, LevelPlayAdInfo info) { reply.failure(error.toString()); }
            public void onAdClosed(LevelPlayAdInfo info) {
                if (loaded == ad) loaded = null;
                if (earned) reply.success("{\"placementId\":" + placement + ",\"rewarded\":true}");
                else reply.pending("Closed before a reward callback. Reconcile the player's server-side reward.");
            }
        }
        ad.setListener(new Listener());
        if (ready && show) present.run();
        else if (ready) reply.success("{\"placementId\":" + placement + ",\"rewarded\":false}");
        else ad.loadAd();
    }
}
