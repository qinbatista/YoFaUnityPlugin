package com.yofagames.nativebridge;

import android.app.Activity;
import java.util.concurrent.atomic.AtomicBoolean;

/** Stable JNI entry. The receiving app edits YoFaNativeAdapter. */
public final class YoFaNativeBridge {
    private YoFaNativeBridge() {}

    public interface Listener {
        void complete(String id, String status, String dataJson, String message);
    }

    public static final class Reply {
        private final String id;
        private final Listener listener;
        private final AtomicBoolean finished = new AtomicBoolean();

        private Reply(String id, Listener listener) { this.id = id; this.listener = listener; }

        public void placeholder() { finish("placeholder", "{}", ""); }
        public void success(String dataJson) { finish("success", dataJson, ""); }
        public void cancelled(String message) { finish("cancelled", "{}", message); }
        public void pending(String message) { finish("pending", "{}", message); }
        public void failure(String message) { finish("failure", "{}", message); }

        private void finish(String status, String dataJson, String message) {
            if (finished.compareAndSet(false, true)) {
                listener.complete(id, status, dataJson == null ? "" : dataJson, message == null ? "" : message);
            }
        }
    }

    public static void dispatch(Activity activity, String id, String operation, String argumentsJson, Listener listener) {
        Reply reply = new Reply(id, listener);
        activity.runOnUiThread(() -> {
            try { YoFaNativeAdapter.handle(activity, operation, argumentsJson, reply); }
            catch (Exception | LinkageError error) { reply.failure(error.toString()); }
        });
    }
}
