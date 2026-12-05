package com.yofagames.nativebridge;

import io.opentelemetry.api.logs.LogRecordBuilder;
import io.opentelemetry.exporter.otlp.http.logs.OtlpHttpLogRecordExporter;
import io.opentelemetry.sdk.common.CompletableResultCode;
import io.opentelemetry.sdk.logs.SdkLoggerProvider;
import io.opentelemetry.sdk.logs.export.BatchLogRecordProcessor;
import java.util.Iterator;
import org.json.JSONObject;

/** Forward analytics operations here from the exported adapter. Supply the receiver's OTLP/HTTP logs endpoint. */
public final class YoFaOpenTelemetry {
    private boolean consent;
    private SdkLoggerProvider provider;

    public synchronized boolean handle(String operation, String argumentsJson, String endpoint, YoFaNativeBridge.Reply reply) throws Exception {
        JSONObject args = new JSONObject(argumentsJson);
        switch (operation) {
            case "setAnalyticsConsent":
                consent = args.getBoolean("consent");
                if (!consent) close();
                reply.success("{}");
                return true;
            case "initializeAnalytics":
                if (!consent) { reply.failure("Analytics consent is required."); return true; }
                if (provider == null) {
                    OtlpHttpLogRecordExporter exporter = OtlpHttpLogRecordExporter.builder().setEndpoint(endpoint).build();
                    provider = SdkLoggerProvider.builder().addLogRecordProcessor(BatchLogRecordProcessor.builder(exporter).build()).build();
                }
                reply.success("{}");
                return true;
            case "track":
                if (!consent || provider == null) { reply.failure("Analytics is inactive."); return true; }
                LogRecordBuilder event = provider.get("yofagames.native").logRecordBuilder().setBody(args.getString("eventName"));
                JSONObject parameters = new JSONObject(args.getString("parametersJson"));
                for (Iterator<String> keys = parameters.keys(); keys.hasNext();) {
                    String key = keys.next();
                    Object value = parameters.get(key);
                    if (value instanceof String) event.setAttribute(io.opentelemetry.api.common.AttributeKey.stringKey(key), (String) value);
                    else if (value instanceof Boolean) event.setAttribute(io.opentelemetry.api.common.AttributeKey.booleanKey(key), (Boolean) value);
                    else if (value instanceof Float || value instanceof Double) event.setAttribute(io.opentelemetry.api.common.AttributeKey.doubleKey(key), ((Number) value).doubleValue());
                    else if (value instanceof Number) event.setAttribute(io.opentelemetry.api.common.AttributeKey.longKey(key), ((Number) value).longValue());
                    else throw new IllegalArgumentException("Expected a primitive analytics parameter: " + key);
                }
                event.emit();
                reply.success("{}");
                return true;
            case "flushAnalytics":
                if (!consent || provider == null) { reply.failure("Analytics is inactive."); return true; }
                CompletableResultCode flush = provider.forceFlush();
                flush.whenComplete(() -> {
                    if (flush.isSuccess()) reply.success("{}");
                    else reply.failure("The OpenTelemetry flush failed.");
                });
                return true;
            case "requestAnalyticsDeletion":
                consent = false;
                close();
                reply.failure("Collection stopped. Route deletion to the receiver's telemetry backend.");
                return true;
            default: return false;
        }
    }

    private void close() {
        if (provider != null) {
            provider.shutdown();
            provider = null;
        }
    }
}
