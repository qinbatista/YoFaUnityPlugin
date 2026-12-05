package com.yofagames.nativebridge;

import com.google.firebase.crashlytics.CustomKeysAndValues;
import com.google.firebase.crashlytics.FirebaseCrashlytics;
import org.json.JSONObject;

public final class YoFaFirebaseCrash {
    private YoFaFirebaseCrash() {}

    public static boolean handle(String operation, String argumentsJson, YoFaNativeBridge.Reply reply) throws Exception {
        if (!operation.equals("reportCrash")) return false;
        JSONObject args = new JSONObject(argumentsJson);
        CustomKeysAndValues details = new CustomKeysAndValues.Builder().putString("gameStack", args.optString("stackTrace")).build();
        FirebaseCrashlytics.getInstance().recordException(new Exception(args.getString("message")), details);
        reply.success("{}");
        return true;
    }
}
