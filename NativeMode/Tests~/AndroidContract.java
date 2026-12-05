package com.yofagames.nativebridge;

import android.app.Activity;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

public final class AndroidContract {
    public static void main(String[] argv) throws Exception {
        List<String> operations = new ArrayList<>(Files.readAllLines(Paths.get(argv[0])));
        operations.add("unknown");
        for (String operation : operations) {
            String id = "id-" + operation;
            boolean replacement = argv[1].equals("replaced") && operation.equals("login");
            String expected = operation.equals("unknown") ? "failure" : replacement ? "success" : "placeholder";
            AtomicInteger count = new AtomicInteger();
            CompletableFuture<Boolean> observed = new CompletableFuture<>();
            YoFaNativeBridge.dispatch(new Activity(), id, operation, "{}", (request, status, json, message) -> {
                count.incrementAndGet();
                observed.complete(id.equals(request) && status.equals(expected) && (!replacement || json.contains("native-player")));
            });
            if (!observed.get(5, TimeUnit.SECONDS) || count.get() != 1) throw new AssertionError(operation);
        }
        System.out.println("Android adapter " + argv[1] + ": " + operations.size() + " dispatches");
    }
}
