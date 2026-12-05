package com.yofagames.nativebridge;

import android.app.Activity;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.tasks.Task;
import com.google.android.gms.games.AuthenticationResult;
import org.json.JSONObject;

/** Platform proof only. A receiver with cross-platform accounts exchanges its server auth code on its backend. */
public final class YoFaPlayGames {
    private YoFaPlayGames() {}

    public static void login(Activity activity, boolean existingOnly, YoFaNativeBridge.Reply reply) {
        PlayGamesSdk.initialize(activity.getApplicationContext());
        GamesSignInClient signIn = PlayGames.getGamesSignInClient(activity);
        Task<AuthenticationResult> result = existingOnly ? signIn.isAuthenticated() : signIn.signIn();
        result.addOnSuccessListener(auth -> {
            if (!auth.isAuthenticated()) { reply.cancelled("No authenticated Play Games player."); return; }
            PlayGames.getPlayersClient(activity).getCurrentPlayer()
                .addOnSuccessListener(player -> reply.success("{\"userId\":" + JSONObject.quote(player.getPlayerId()) + "}"))
                .addOnFailureListener(error -> reply.failure(error.toString()));
        }).addOnFailureListener(error -> reply.failure(error.toString()));
    }
}
