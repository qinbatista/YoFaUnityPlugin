#import <Foundation/Foundation.h>

// Call the block once with placeholder, success, cancelled, pending or failure.
typedef void (^YoFaNativeReply)(NSString *status, NSDictionary *data, NSString *message);
void YoFaNativeHandle(NSString *operation, NSDictionary *arguments, YoFaNativeReply reply);
