package com.yofagames.nativebridge;

import android.content.Context;
import android.os.Bundle;
import com.google.firebase.analytics.FirebaseAnalytics;
import java.util.Iterator;
import org.json.JSONObject;

/** Disable collection in the app manifest before startup. Use one instance after the receiver configures Firebase. */
public final class YoFaFirebaseAnalytics {
    private boolean consent;

    public boolean handle(Context context, String operation, String argumentsJson, YoFaNativeBridge.Reply reply) throws Exception {
        switch (operation) {
            case "setAnalyticsConsent":
                consent = new JSONObject(argumentsJson).getBoolean("consent");
                FirebaseAnalytics.getInstance(context).setAnalyticsCollectionEnabled(consent);
                reply.success("{}");
                return true;
            case "requestAnalyticsDeletion":
                consent = false;
                FirebaseAnalytics analytics = FirebaseAnalytics.getInstance(context);
                analytics.setAnalyticsCollectionEnabled(false);
                analytics.resetAnalyticsData();
                reply.failure("Local measurement was reset. Request historical deletion on the game's backend.");
                return true;
            case "initializeAnalytics":
            case "track":
            case "flushAnalytics":
                if (!consent) { reply.failure("Analytics consent is required."); return true; }
                break;
            default: return false;
        }
        if (operation.equals("flushAnalytics")) {
            reply.failure("Firebase Analytics schedules delivery and has no public flush API.");
            return true;
        }
        FirebaseAnalytics analytics = FirebaseAnalytics.getInstance(context);
        if (operation.equals("track")) {
            JSONObject args = new JSONObject(argumentsJson);
            JSONObject values = new JSONObject(args.getString("parametersJson"));
            Bundle event = new Bundle();
            for (Iterator<String> keys = values.keys(); keys.hasNext();) {
                String key = keys.next();
                Object value = values.get(key);
                if (value instanceof String) event.putString(key, (String) value);
                else if (value instanceof Boolean) event.putLong(key, (Boolean) value ? 1L : 0L);
                else if (value instanceof Float || value instanceof Double) event.putDouble(key, ((Number) value).doubleValue());
                else if (value instanceof Number) event.putLong(key, ((Number) value).longValue());
                else { reply.failure("Expected a primitive analytics value."); return true; }
            }
            analytics.logEvent(args.getString("eventName"), event);
        }
        reply.success("{}");
        return true;
    }
}
