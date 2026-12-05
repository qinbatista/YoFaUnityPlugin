#import "YoFaNativeAdapter.h"
#import <FirebaseCrashlytics/FirebaseCrashlytics.h>

BOOL YoFaFirebaseCrash(NSString *operation, NSDictionary *args, YoFaNativeReply reply) {
    if (![operation isEqual:@"reportCrash"]) return NO;
    NSMutableDictionary *info = [@{NSLocalizedDescriptionKey:args[@"message"] ?: @"Game nonfatal"} mutableCopy];
    if ([args[@"stackTrace"] isKindOfClass:NSString.class]) info[@"gameStack"] = args[@"stackTrace"];
    [FIRCrashlytics.crashlytics recordError:[NSError errorWithDomain:@"YoFaGames.Native" code:1 userInfo:info]];
    reply(@"success", @{}, @"");
    return YES;
}
