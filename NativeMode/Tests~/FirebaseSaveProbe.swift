import Foundation

@main
struct FirebaseSaveProbe {
    static func main() async throws {
        let env = ProcessInfo.processInfo.environment
        let argv = CommandLine.arguments
        var args = ["slotId": env["YOFA_SLOT"]!, "dataBase64": argv[2]]
        if argv.count == 4 { args["expectedRevision"] = argv[3] }
        let outcome: NSDictionary = await withCheckedContinuation { continuation in
            _ = YoFaFirebaseSave.handle(argv[1], arguments: args as NSDictionary, databaseURL: env["YOFA_URL"]!,
                                        uid: env["YOFA_UID"]!, idToken: env["YOFA_TOKEN"]!) { status, data, message in
                continuation.resume(returning: ["status": status, "data": data, "message": message])
            }
        }
        let bytes = try JSONSerialization.data(withJSONObject: outcome)
        print(String(decoding: bytes, as: UTF8.self))
    }
}
