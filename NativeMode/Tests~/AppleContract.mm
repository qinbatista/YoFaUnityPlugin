#import <Foundation/Foundation.h>

extern "C" void YoFaNativeDispatch(const char *, const char *, const char *, void (*)(const char *, const char *, const char *, const char *));
static NSString *current, *expected;
static int replies;

static void receive(const char *identifier, const char *status, const char *json, const char *message) {
    if (![current isEqualToString:@(identifier)] || ![expected isEqualToString:@(status)] ||
        ([expected isEqual:@"success"] && ![@(json) containsString:@"native-player"])) exit(2);
    replies++;
}

int main(int argc, const char *argv[]) {
    @autoreleasepool {
        NSString *file = [NSString stringWithContentsOfFile:@(argv[1]) encoding:NSUTF8StringEncoding error:nullptr];
        NSMutableArray *operations = [[[file stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet] componentsSeparatedByString:@"\n"] mutableCopy];
        [operations addObject:@"unknown"];
        BOOL replaced = strcmp(argv[2], "replaced") == 0;
        for (NSString *operation in operations) {
            current = [@"id-" stringByAppendingString:operation];
            expected = [operation isEqual:@"unknown"] ? @"failure" : replaced && [operation isEqual:@"login"] ? @"success" : @"placeholder";
            replies = 0;
            YoFaNativeDispatch(current.UTF8String, operation.UTF8String, "{}", receive);
            NSDate *end = [NSDate dateWithTimeIntervalSinceNow:3];
            while (!replies && end.timeIntervalSinceNow > 0) [NSRunLoop.mainRunLoop runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.01]];
            if (replies != 1) return 3;
        }
        printf("Apple adapter %s: %lu dispatches\n", argv[2], (unsigned long)operations.count);
        return 0;
    }
}
