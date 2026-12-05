package com.yofagames.nativebridge;

import android.app.Activity;

/** Edit this file in the exported unityLibrary. Keep the reply for asynchronous SDK callbacks. */
public final class YoFaNativeAdapter {
    private YoFaNativeAdapter() {}

    public static void handle(Activity activity, String operation, String argumentsJson, YoFaNativeBridge.Reply reply) throws Exception {
        switch (operation) {
            case "purchase":
            case "refreshStore":
            case "finishPurchase":
            case "login":
            case "resumeSession":
            case "signOut":
            case "deleteAccount":
            case "setAnalyticsConsent":
            case "initializeAnalytics":
            case "track":
            case "flushAnalytics":
            case "requestAnalyticsDeletion":
            case "showAd":
            case "loadAd":
            case "save":
            case "load":
            case "deleteSave":
            case "fetchConfig":
            case "reportCrash":
                reply.placeholder();
                return;
            default:
                reply.failure("Unknown YoFa operation: " + operation);
        }
    }
}
