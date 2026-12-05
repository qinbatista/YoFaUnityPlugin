import Foundation

/// Firebase Realtime Database REST, using the receiver's signed-in account and current Firebase ID token.
@objc(YoFaFirebaseSave)
public final class YoFaFirebaseSave: NSObject, URLSessionTaskDelegate {
    public typealias Reply = (String, NSDictionary, String) -> Void
    private static let transport: URLSession = {
        let configuration = URLSessionConfiguration.ephemeral
        // Firebase uses ETags as save revisions. A cached GET can add If-None-Match to a later mutation.
        configuration.urlCache = nil
        return URLSession(configuration: configuration, delegate: YoFaFirebaseSave(), delegateQueue: nil)
    }()

    public func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                           newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
        completionHandler(nil)
    }

    @objc(handle:arguments:databaseURL:uid:idToken:reply:)
    public static func handle(_ operation: String, arguments: NSDictionary, databaseURL: String, uid: String, idToken: String,
                              reply: @escaping Reply) -> Bool {
        guard ["save", "load", "deleteSave"].contains(operation) else { return false }
        let forbidden = CharacterSet(charactersIn: ".#$[]/").union(.controlCharacters)
        guard let slot = arguments["slotId"] as? String, !slot.isEmpty, !uid.isEmpty, !idToken.isEmpty,
              slot.rangeOfCharacter(from: forbidden) == nil, uid.rangeOfCharacter(from: forbidden) == nil,
              var url = URLComponents(string: databaseURL), let host = url.host, url.user == nil, url.password == nil, url.fragment == nil else {
            reply("failure", [:], "A signed-in Firebase player, database URL and valid save slot are required."); return true
        }
        let emulator = ["localhost", "127.0.0.1"].contains(host)
        guard url.scheme == "https" || (emulator && url.scheme == "http") else {
            reply("failure", [:], "Use a secure Firebase database URL or the local Emulator Suite."); return true
        }
        url.path = "/players/\(uid)/saves/\(slot).json"
        url.queryItems = (emulator ? (url.queryItems ?? []).filter { $0.name == "ns" } : []) + [URLQueryItem(name: "auth", value: idToken)]
        guard let address = url.url else { reply("failure", [:], "Invalid Firebase endpoint."); return true }
        var request = URLRequest(url: address)
        request.timeoutInterval = 25
        request.httpMethod = operation == "save" ? "PUT" : operation == "load" ? "GET" : "DELETE"
        request.setValue("true", forHTTPHeaderField: "X-Firebase-ETag")
        if operation == "save" {
            guard let data = arguments["dataBase64"] as? String,
                  let body = try? JSONSerialization.data(withJSONObject: ["dataBase64": data]) else {
                reply("failure", [:], "Missing save bytes."); return true
            }
            request.httpBody = body
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
            if let revision = arguments["expectedRevision"] as? String, !revision.isEmpty {
                request.setValue(revision, forHTTPHeaderField: "If-Match")
            }
        }
        transport.dataTask(with: request) { data, response, error in
            guard error == nil, let http = response as? HTTPURLResponse else {
                reply("failure", [:], "Firebase save transport failed."); return
            }
            guard (200..<300).contains(http.statusCode) else {
                reply("failure", [:], http.statusCode == 412 ? "Save revision conflict." : "Firebase database HTTP \(http.statusCode)"); return
            }
            var result = ["slotId": slot]
            if operation != "deleteSave" {
                guard let revision = http.value(forHTTPHeaderField: "ETag"), !revision.isEmpty else {
                    reply("failure", [:], "Firebase did not return a revision."); return
                }
                result["revision"] = revision
                if operation == "load" {
                    guard let data, let value = try? JSONSerialization.jsonObject(with: data) as? [String: String],
                          let bytes = value["dataBase64"] else { reply("failure", [:], "Missing or invalid save slot."); return }
                    result["dataBase64"] = bytes
                }
            }
            reply("success", result as NSDictionary, "")
        }.resume()
        return true
    }
}
