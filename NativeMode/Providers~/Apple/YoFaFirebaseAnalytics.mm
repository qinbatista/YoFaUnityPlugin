#import "YoFaNativeAdapter.h"
#import <FirebaseAnalytics/FirebaseAnalytics.h>

// Configure FirebaseApp on the receiver, with analytics collection disabled by default in Info.plist.
BOOL YoFaFirebaseAnalytics(NSString *operation, NSDictionary *args, YoFaNativeReply reply) {
    static BOOL consent;
    if ([operation isEqual:@"setAnalyticsConsent"]) {
        consent = [args[@"consent"] boolValue];
        [FIRAnalytics setAnalyticsCollectionEnabled:consent];
        reply(@"success", @{}, @""); return YES;
    }
    if ([operation isEqual:@"requestAnalyticsDeletion"]) {
        consent = NO;
        [FIRAnalytics setAnalyticsCollectionEnabled:NO];
        [FIRAnalytics resetAnalyticsData];
        reply(@"failure", @{}, @"Local collection and identity were cleared. The receiver must request historical deletion on its backend."); return YES;
    }
    if (![@[@"initializeAnalytics", @"track", @"flushAnalytics"] containsObject:operation]) return NO;
    if (!consent) { reply(@"failure", @{}, @"Analytics consent is required."); return YES; }
    if ([operation isEqual:@"flushAnalytics"]) { reply(@"failure", @{}, @"Firebase Analytics schedules delivery and has no public flush API."); return YES; }
    if ([operation isEqual:@"track"]) {
        NSString *json = args[@"parametersJson"];
        id parameters = [NSJSONSerialization JSONObjectWithData:[json dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nullptr];
        if (![parameters isKindOfClass:NSDictionary.class]) { reply(@"failure", @{}, @"Analytics parameters must be a JSON object."); return YES; }
        for (id value in [parameters allValues]) {
            if (![value isKindOfClass:NSString.class] && ![value isKindOfClass:NSNumber.class]) { reply(@"failure", @{}, @"Expected a primitive analytics value."); return YES; }
        }
        [FIRAnalytics logEventWithName:args[@"eventName"] parameters:parameters];
    }
    reply(@"success", @{}, @""); return YES;
}
