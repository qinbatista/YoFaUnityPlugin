package com.yofagames.nativebridge;

import android.app.Activity;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.TimeUnit;
import org.json.JSONObject;

public final class FirebaseSaveProbe {
    public static void main(String[] argv) throws Exception {
        JSONObject args = new JSONObject().put("slotId", System.getenv("YOFA_SLOT")).put("dataBase64", argv[1]);
        if (argv.length == 3) args.put("expectedRevision", argv[2]);
        CompletableFuture<String> response = new CompletableFuture<>();
        YoFaNativeBridge.dispatch(new Activity(), "save-contract", argv[0], args.toString(), (id, status, json, message) -> {
            try {
                response.complete(new JSONObject().put("status", status).put("data", new JSONObject(json)).put("message", message).toString());
            } catch (Exception error) { response.completeExceptionally(error); }
        });
        System.out.println(response.get(25, TimeUnit.SECONDS));
    }
}
