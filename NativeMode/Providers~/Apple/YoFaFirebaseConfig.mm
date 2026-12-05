#import "YoFaNativeAdapter.h"
#import <FirebaseRemoteConfig/FirebaseRemoteConfig.h>

BOOL YoFaFirebaseConfig(NSString *operation, NSDictionary *args, YoFaNativeReply reply) {
    if (![operation isEqual:@"fetchConfig"]) return NO;
    NSDictionary *(^object)(NSString *) = ^NSDictionary *(NSString *json) {
        if (![json isKindOfClass:NSString.class]) return nil;
        id value = [NSJSONSerialization JSONObjectWithData:[json dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nullptr];
        return [value isKindOfClass:NSDictionary.class] ? value : nil;
    };
    NSMutableDictionary *values = [object(args[@"defaultsJson"]) mutableCopy];
    NSDictionary *attributes = object(args[@"attributesJson"]);
    if (!values || !attributes || attributes.count) {
        reply(@"failure", @{}, @"Supply JSON defaults and map custom attributes to the receiver's Firebase signals.");
        return YES;
    }
    FIRRemoteConfig *config = FIRRemoteConfig.remoteConfig;
    [config fetchAndActivateWithCompletionHandler:^(FIRRemoteConfigFetchAndActivateStatus status, NSError *error) {
        if (error || status == FIRRemoteConfigFetchAndActivateStatusError) {
            reply(@"failure", @{}, error.localizedDescription ?: @"Firebase fetch failed."); return;
        }
        for (NSString *key in [config allKeysFromSource:FIRRemoteConfigSourceRemote]) {
            FIRRemoteConfigValue *value = [config configValueForKey:key];
            id original = values[key];
            id replacement = value.stringValue;
            if ([original isKindOfClass:NSNumber.class])
                replacement = CFGetTypeID((__bridge CFTypeRef)original) == CFBooleanGetTypeID() ? @(value.boolValue) : value.numberValue;
            else if ([original isKindOfClass:NSDictionary.class] || [original isKindOfClass:NSArray.class]) {
                replacement = value.JSONValue;
                BOOL expectedObject = [original isKindOfClass:NSDictionary.class];
                if (![replacement isKindOfClass:(expectedObject ? NSDictionary.class : NSArray.class)]) replacement = nil;
            }
            if (!replacement) { reply(@"failure", @{}, @"Invalid Firebase parameter type."); return; }
            values[key] = replacement;
        }
        NSError *encodeError;
        NSData *encoded = [NSJSONSerialization dataWithJSONObject:values options:0 error:&encodeError];
        if (!encoded) { reply(@"failure", @{}, encodeError.localizedDescription); return; }
        NSString *source = status == FIRRemoteConfigFetchAndActivateStatusSuccessFetchedFromRemote ? @"activated" : @"current";
        reply(@"success", @{@"valuesJson":[[NSString alloc] initWithData:encoded encoding:NSUTF8StringEncoding], @"configSource":source}, @"");
    }];
    return YES;
}
