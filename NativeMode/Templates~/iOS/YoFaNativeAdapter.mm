#import "YoFaNativeAdapter.h"

// Edit this file in the exported Xcode project. An SDK completion handler may retain the reply block.
void YoFaNativeHandle(NSString *operation, NSDictionary *arguments, YoFaNativeReply reply) {
    NSArray<NSString *> *previewOperations = @[
        @"purchase", @"refreshStore", @"finishPurchase", @"login", @"resumeSession", @"signOut", @"deleteAccount",
        @"setAnalyticsConsent", @"initializeAnalytics", @"track", @"flushAnalytics", @"requestAnalyticsDeletion",
        @"showAd", @"loadAd", @"save", @"load", @"deleteSave", @"fetchConfig", @"reportCrash"
    ];
    if ([previewOperations containsObject:operation]) {
        reply(@"placeholder", @{}, @"");
        return;
    }
    reply(@"failure", @{}, [@"Unknown YoFa operation: " stringByAppendingString:operation]);
}
