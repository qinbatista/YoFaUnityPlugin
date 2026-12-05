#import "YoFaNativeAdapter.h"

typedef void (*YoFaManagedReply)(const char *, const char *, const char *, const char *);

extern "C" __attribute__((visibility("default")))
void YoFaNativeDispatch(const char *requestId, const char *method, const char *json, YoFaManagedReply callback) {
    NSString *identifier = [NSString stringWithUTF8String:requestId];
    NSString *operation = [NSString stringWithUTF8String:method];
    NSData *input = [[NSString stringWithUTF8String:json] dataUsingEncoding:NSUTF8StringEncoding];
    dispatch_async(dispatch_get_main_queue(), ^{
        NSObject *lock = [NSObject new];
        __block BOOL finished = NO;
        YoFaNativeReply reply = ^(NSString *status, NSDictionary *data, NSString *message) {
            @synchronized (lock) {
                if (finished) return;
                finished = YES;
            }
            NSDictionary *object = data ?: @{};
            NSData *bytes = [NSJSONSerialization isValidJSONObject:object] ?
                [NSJSONSerialization dataWithJSONObject:object options:0 error:nullptr] : nil;
            NSString *text = bytes ? [[NSString alloc] initWithData:bytes encoding:NSUTF8StringEncoding] : @"{}";
            callback(identifier.UTF8String, bytes ? status.UTF8String : "failure", text.UTF8String,
                     bytes ? (message ?: @"").UTF8String : "Invalid native result JSON.");
        };
        @try {
            NSError *error = nil;
            id arguments = [NSJSONSerialization JSONObjectWithData:input options:0 error:&error];
            if (![arguments isKindOfClass:[NSDictionary class]]) reply(@"failure", @{}, error.localizedDescription ?: @"Expected an argument object.");
            else YoFaNativeHandle(operation, arguments, reply);
        }
        @catch (NSException *exception) { reply(@"failure", @{}, exception.reason); }
    });
}
