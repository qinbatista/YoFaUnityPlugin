#import "YoFaNativeAdapter.h"
#import <IronSource/IronSource.h>

@interface YoFaLevelPlayPlacement : NSObject<LPMRewardedAdDelegate>
@property(nonatomic, strong) LPMRewardedAd *ad;
@property(nonatomic, weak) UIViewController *presenter;
@property(nonatomic, copy) YoFaNativeReply reply;
@property(nonatomic, copy) NSString *unitID;
@property(nonatomic, copy) NSString *placement;
@property(nonatomic, copy) NSString *networkPlacement;
@property(nonatomic) BOOL show;
@property(nonatomic) BOOL earned;
@end

@implementation YoFaLevelPlayPlacement
- (void)ready {
    if (self.show) [self.ad showAdWithViewController:self.presenter placementName:self.networkPlacement];
    else self.reply(@"success", @{@"placementId":self.placement, @"rewarded":@NO}, @"");
}
- (void)didLoadAdWithAdInfo:(LPMAdInfo *)info { [self ready]; }
- (void)didFailToLoadAdWithAdUnitId:(NSString *)unitID error:(NSError *)error { self.reply(@"failure", @{}, error.localizedDescription); }
- (void)didDisplayAdWithAdInfo:(LPMAdInfo *)info {}
- (void)didRewardAdWithAdInfo:(LPMAdInfo *)info reward:(LPMReward *)reward { self.earned = YES; }
- (void)didFailToDisplayAdWithAdInfo:(LPMAdInfo *)info error:(NSError *)error { self.reply(@"failure", @{}, error.localizedDescription); }
- (void)didCloseAdWithAdInfo:(LPMAdInfo *)info {
    self.ad = nil;
    if (self.earned) self.reply(@"success", @{@"placementId":self.placement, @"rewarded":@YES}, @"");
    else self.reply(@"pending", @{}, @"Closed before a reward callback. Reconcile the player's server-side reward.");
}
- (void)didClickAdWithAdInfo:(LPMAdInfo *)info {}
@end

BOOL YoFaLevelPlayRewarded(NSString *operation, NSDictionary *args, NSString *appKey, NSString *unitID,
                          NSString *networkPlacement, UIViewController *presenter, YoFaNativeReply reply) {
    BOOL show = [operation isEqual:@"showAd"];
    if (!show && ![operation isEqual:@"loadAd"]) return NO;
    if (![args[@"format"] isEqual:@"rewarded"] || !appKey.length || !unitID.length || (show && !presenter)) {
        reply(@"failure", @{}, @"Configure a LevelPlay rewarded unit and a presenter for show.");
        return YES;
    }
    static NSString *initializedKey;
    static YoFaLevelPlayPlacement *current;
    void (^start)(void) = ^{
        BOOL ready = [current.unitID isEqual:unitID] && current.ad.isAdReady;
        if (!ready) {
            current = [YoFaLevelPlayPlacement new];
            current.ad = [[LPMRewardedAd alloc] initWithAdUnitId:unitID];
            current.unitID = unitID;
        }
        current.show = show;
        current.earned = NO;
        current.presenter = presenter;
        current.placement = args[@"placementId"];
        current.networkPlacement = networkPlacement;
        current.reply = reply;
        [current.ad setDelegate:current];
        if (ready) [current ready];
        else [current.ad loadAd];
    };
    if ([initializedKey isEqual:appKey]) start();
    else if (initializedKey) reply(@"failure", @{}, @"The LevelPlay app key changed during this session.");
    else {
        LPMInitRequest *request = [[[LPMInitRequestBuilder alloc] initWithAppKey:appKey] build];
        [LevelPlay initWithRequest:request completion:^(LPMConfiguration *config, NSError *error) {
            dispatch_async(dispatch_get_main_queue(), ^{
                if (error || !config) reply(@"failure", @{}, error.localizedDescription ?: @"LevelPlay initialization failed.");
                else { initializedKey = [appKey copy]; start(); }
            });
        }];
    }
    return YES;
}
