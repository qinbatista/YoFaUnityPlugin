package com.yofagames.nativebridge;

import com.google.firebase.remoteconfig.FirebaseRemoteConfig;
import com.google.firebase.remoteconfig.FirebaseRemoteConfigValue;
import java.util.Map;
import org.json.JSONArray;
import org.json.JSONObject;

public final class YoFaFirebaseConfig {
    private YoFaFirebaseConfig() {}

    public static boolean handle(String operation, String argumentsJson, YoFaNativeBridge.Reply reply) throws Exception {
        if (!operation.equals("fetchConfig")) return false;
        JSONObject args = new JSONObject(argumentsJson);
        if (new JSONObject(args.getString("attributesJson")).length() != 0) {
            reply.failure("Map game attributes to this Firebase project's custom signals before fetching.");
            return true;
        }
        JSONObject values = new JSONObject(args.getString("defaultsJson"));
        FirebaseRemoteConfig config = FirebaseRemoteConfig.getInstance();
        config.fetchAndActivate().addOnFailureListener(error -> reply.failure(error.toString())).addOnSuccessListener(changed -> {
            try {
                for (Map.Entry<String, FirebaseRemoteConfigValue> entry : config.getAll().entrySet()) {
                    FirebaseRemoteConfigValue value = entry.getValue();
                    if (value.getSource() != FirebaseRemoteConfig.VALUE_SOURCE_REMOTE) continue;
                    Object original = values.opt(entry.getKey());
                    Object result = value.asString();
                    if (original instanceof Boolean) result = value.asBoolean();
                    else if (original instanceof Number) result = value.asDouble();
                    else if (original instanceof JSONObject) result = new JSONObject(value.asString());
                    else if (original instanceof JSONArray) result = new JSONArray(value.asString());
                    values.put(entry.getKey(), result);
                }
                reply.success(new JSONObject().put("valuesJson", values.toString()).put("configSource", changed ? "activated" : "current").toString());
            } catch (Exception error) { reply.failure(error.toString()); }
        });
        return true;
    }
}
