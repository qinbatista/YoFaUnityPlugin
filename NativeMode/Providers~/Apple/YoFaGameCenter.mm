#import "YoFaNativeAdapter.h"
#import <GameKit/GameKit.h>
#import <UIKit/UIKit.h>

// Forward platform login/resume here after enabling Game Center for the actual App ID.
// The export supplies its own active presenter, e.g. UnityGetGLViewController().
void YoFaGameCenterLogin(UIViewController *presenter, BOOL existingOnly, YoFaNativeReply reply) {
    GKLocalPlayer *player = GKLocalPlayer.localPlayer;
    if (player.isAuthenticated) {
        reply(@"success", @{@"userId": player.gamePlayerID}, @"");
        return;
    }
    if (existingOnly) {
        reply(@"failure", @{}, @"No authenticated Game Center player.");
        return;
    }
    __block YoFaNativeReply completion = [reply copy];
    __weak UIViewController *presentingController = presenter;
    player.authenticateHandler = ^(UIViewController *screen, NSError *error) {
        if (!completion) return;
        if (screen && presentingController) {
            [presentingController presentViewController:screen animated:YES completion:nil];
            return;
        }
        YoFaNativeReply terminal = completion;
        completion = nil;
        GKLocalPlayer *authenticated = GKLocalPlayer.localPlayer;
        if (authenticated.isAuthenticated) terminal(@"success", @{@"userId": authenticated.gamePlayerID}, @"");
        else terminal([error.domain isEqualToString:GKErrorDomain] && error.code == GKErrorCancelled ? @"cancelled" : @"failure",
                   @{}, error.localizedDescription ?: @"Game Center could not authenticate.");
    };
}
