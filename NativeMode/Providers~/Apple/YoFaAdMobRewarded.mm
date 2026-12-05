#import "YoFaNativeAdapter.h"
#import <GoogleMobileAds/GoogleMobileAds.h>

@interface YoFaRewardedPresentation : NSObject<GADFullScreenContentDelegate>
@property(nonatomic, strong) GADRewardedAd *ad;
@property(nonatomic, copy) YoFaNativeReply reply;
@property(nonatomic, copy) NSString *placement;
@property(nonatomic) BOOL earned;
@end

@implementation YoFaRewardedPresentation
- (void)adDidDismissFullScreenContent:(id<GADFullScreenPresentingAd>)ad {
    self.reply(@"success", @{@"placementId": self.placement, @"rewarded": @(self.earned)}, @"");
    self.reply = nil;
    self.ad = nil;
}
- (void)ad:(id<GADFullScreenPresentingAd>)ad didFailToPresentFullScreenContentWithError:(NSError *)error {
    self.reply(@"failure", @{}, error.localizedDescription);
    self.reply = nil;
    self.ad = nil;
}
@end

// Call after the app's ads-consent flow. unitID comes from the export, independently of the game placement.
BOOL YoFaAdMobRewarded(NSString *operation, NSDictionary *args, NSString *unitID, UIViewController *presenter, YoFaNativeReply reply) {
    if (![@[@"loadAd", @"showAd"] containsObject:operation]) return NO;
    if (![args[@"format"] isEqual:@"rewarded"] || unitID.length == 0) { reply(@"failure", @{}, @"Configure a rewarded ad unit."); return YES; }
    static GADRewardedAd *loaded;
    static NSString *loadedUnit;
    static YoFaRewardedPresentation *presentation;
    NSString *placement = args[@"placementId"];
    BOOL show = [operation isEqual:@"showAd"];
    void (^ready)(GADRewardedAd *) = ^(GADRewardedAd *ad) {
        if (!show) {
            loaded = ad; loadedUnit = [unitID copy];
            reply(@"success", @{@"placementId": placement, @"rewarded": @NO}, @"");
            return;
        }
        loaded = nil; loadedUnit = nil;
        presentation = [YoFaRewardedPresentation new];
        presentation.ad = ad;
        presentation.reply = reply;
        presentation.placement = placement;
        ad.fullScreenContentDelegate = presentation;
        YoFaRewardedPresentation *owner = presentation;
        [ad presentFromRootViewController:presenter userDidEarnRewardHandler:^{ owner.earned = YES; }];
    };
    if (show && loaded && [loadedUnit isEqual:unitID]) { ready(loaded); return YES; }
    [GADMobileAds.sharedInstance startWithCompletionHandler:^(GADInitializationStatus *status) {
        [GADRewardedAd loadWithAdUnitID:unitID request:[GADRequest request] completionHandler:^(GADRewardedAd *ad, NSError *error) {
            if (ad) ready(ad);
            else reply(@"failure", @{}, error.localizedDescription ?: @"AdMob returned no ad.");
        }];
    }];
    return YES;
}
