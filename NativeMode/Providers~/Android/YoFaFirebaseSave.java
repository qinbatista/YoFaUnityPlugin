package com.yofagames.nativebridge;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import org.json.JSONObject;

/** Firebase Realtime Database REST. Supply the current Firebase user's UID and short-lived ID token. */
public final class YoFaFirebaseSave {
    private YoFaFirebaseSave() {}

    public static boolean handle(String operation, String argumentsJson, String databaseUrl, String uid, String idToken,
                                 YoFaNativeBridge.Reply reply) throws Exception {
        if (!operation.equals("save") && !operation.equals("load") && !operation.equals("deleteSave")) return false;
        JSONObject args = new JSONObject(argumentsJson);
        String slot = args.getString("slotId");
        if (!validKey(uid) || !validKey(slot) || idToken == null || idToken.isEmpty()) {
            reply.failure("A signed-in Firebase player and valid save slot are required.");
            return true;
        }
        URI base = new URI(databaseUrl);
        String host = base.getHost();
        boolean emulator = "localhost".equals(host) || "127.0.0.1".equals(host) || "10.0.2.2".equals(host);
        if (host == null || base.getUserInfo() != null || base.getFragment() != null ||
            !("https".equals(base.getScheme()) || (emulator && "http".equals(base.getScheme()))))
            throw new IllegalArgumentException("Use a secure Firebase database URL or the local Emulator Suite.");
        // The emulator uses the optional ns query. Firebase ID tokens use URL-safe JWT characters.
        if (!idToken.matches("[A-Za-z0-9._-]+")) throw new IllegalArgumentException("Invalid Firebase ID token.");
        String query = (emulator && base.getRawQuery() != null ? base.getRawQuery() + "&" : "") + "auth=" + idToken;
        URI url = new URI(base.getScheme(), null, host, base.getPort(), "/players/" + uid + "/saves/" + slot + ".json", query, null);
        new Thread(() -> request(operation, args, slot, url, reply), "YoFa Firebase save").start();
        return true;
    }

    private static boolean validKey(String key) {
        return key != null && !key.isEmpty() && !key.matches(".*[.#$\\[\\]/\\p{Cntrl}].*") && !key.contains("\n") && !key.contains("\r");
    }

    private static void request(String operation, JSONObject args, String slot, URI url, YoFaNativeBridge.Reply reply) {
        HttpURLConnection connection = null;
        try {
            connection = (HttpURLConnection) url.toURL().openConnection();
            connection.setInstanceFollowRedirects(false);
            connection.setConnectTimeout(15000);
            connection.setReadTimeout(20000);
            connection.setRequestMethod(operation.equals("save") ? "PUT" : operation.equals("load") ? "GET" : "DELETE");
            connection.setRequestProperty("X-Firebase-ETag", "true");
            if (operation.equals("save")) {
                String expected = args.optString("expectedRevision");
                if (!expected.isEmpty()) connection.setRequestProperty("If-Match", expected);
                connection.setDoOutput(true);
                connection.setRequestProperty("Content-Type", "application/json");
                JSONObject body = new JSONObject().put("dataBase64", args.getString("dataBase64"));
                try (OutputStream out = connection.getOutputStream()) { out.write(body.toString().getBytes(StandardCharsets.UTF_8)); }
            }
            int code = connection.getResponseCode();
            if (code < 200 || code >= 300) { reply.failure(code == 412 ? "Save revision conflict." : "Firebase database HTTP " + code); return; }
            JSONObject data = new JSONObject().put("slotId", slot);
            if (!operation.equals("deleteSave")) {
                String revision = connection.getHeaderField("ETag");
                if (revision == null || revision.isEmpty()) { reply.failure("Firebase did not return a revision."); return; }
                data.put("revision", revision);
                if (operation.equals("load")) {
                    StringBuilder body = new StringBuilder();
                    try (BufferedReader reader = new BufferedReader(new InputStreamReader(connection.getInputStream(), StandardCharsets.UTF_8))) {
                        String line;
                        while ((line = reader.readLine()) != null) body.append(line);
                    }
                    if (body.toString().equals("null")) { reply.failure("Save slot does not exist."); return; }
                    data.put("dataBase64", new JSONObject(body.toString()).getString("dataBase64"));
                }
            }
            reply.success(data.toString());
        } catch (Exception error) {
            // Some network exceptions embed the request URL, which contains the ID token.
            reply.failure("Firebase save request failed (" + error.getClass().getSimpleName() + ").");
        } finally { if (connection != null) connection.disconnect(); }
    }
}
