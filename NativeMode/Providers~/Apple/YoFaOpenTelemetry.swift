import Foundation
import CoreFoundation
import OpenTelemetryApi
import OpenTelemetrySdk
import OpenTelemetryProtocolExporterHttp

// Keep one instance in the exported adapter. Supply the receiver's OTLP/HTTP logs endpoint.
@objc(YoFaOpenTelemetry) public final class YoFaOpenTelemetry: NSObject {
    private let queue = DispatchQueue(label: "com.yofagames.native.telemetry")
    private var consent = false
    private var logger: OpenTelemetryApi.Logger?
    private var processor: SimpleLogRecordProcessor?

    @objc(handle:arguments:endpoint:reply:)
    public func handle(_ operation: String, arguments: NSDictionary, endpoint: String,
                       reply: @escaping (String, NSDictionary, String) -> Void) -> Bool {
        let operations = ["setAnalyticsConsent", "initializeAnalytics", "track",
                          "flushAnalytics", "requestAnalyticsDeletion"]
        guard operations.contains(operation) else { return false }
        queue.async(execute: DispatchWorkItem {
            switch operation {
            case "setAnalyticsConsent":
                guard let flag = arguments["consent"] as? NSNumber,
                      CFGetTypeID(flag) == CFBooleanGetTypeID() else {
                    reply("failure", [:], "Expected an analytics consent flag.")
                    return
                }
                self.consent = flag.boolValue
                if !self.consent { self.stop() }
            case "requestAnalyticsDeletion":
                self.consent = false
                self.stop()
                reply("failure", [:], "Collection stopped. Route deletion to the receiver's telemetry backend.")
                return
            case "initializeAnalytics":
                guard self.consent else {
                    reply("failure", [:], "Analytics consent is required.")
                    return
                }
                guard let url = URL(string: endpoint), url.host != nil,
                      ["https", "http"].contains(url.scheme?.lowercased() ?? "") else {
                    reply("failure", [:], "Configure the OTLP/HTTP logs endpoint.")
                    return
                }
                if self.logger == nil {
                    let processor = SimpleLogRecordProcessor(logRecordExporter: OtlpHttpLogExporter(endpoint: url))
                    self.processor = processor
                    self.logger = LoggerProviderSdk(logRecordProcessors: [processor]).get(instrumentationScopeName: "yofagames.native")
                }
            case "track":
                guard self.consent, let logger = self.logger else {
                    reply("failure", [:], "Analytics is inactive.")
                    return
                }
                guard let name = arguments["eventName"] as? String, !name.isEmpty,
                      let json = arguments["parametersJson"] as? String,
                      let parameters = try? JSONSerialization.jsonObject(with: Data(json.utf8)) as? [String: Any] else {
                    reply("failure", [:], "Expected an event name and a JSON object of parameters.")
                    return
                }
                var attributes: [String: AttributeValue] = [:]
                for (key, value) in parameters {
                    if let text = value as? String {
                        attributes[key] = .string(text)
                    } else if let number = value as? NSNumber {
                        if CFGetTypeID(number) == CFBooleanGetTypeID() {
                            attributes[key] = .bool(number.boolValue)
                        } else if ["f", "d"].contains(String(cString: number.objCType)) {
                            attributes[key] = .double(number.doubleValue)
                        } else {
                            attributes[key] = .int(number.intValue)
                        }
                    } else {
                        reply("failure", [:], "Expected a primitive analytics parameter: " + key)
                        return
                    }
                }
                logger.logRecordBuilder().setEventName(name).setBody(.string(name)).setAttributes(attributes).emit()
            default: // flushAnalytics
                guard self.consent, let processor = self.processor else {
                    reply("failure", [:], "Analytics is inactive.")
                    return
                }
                guard processor.forceFlush(explicitTimeout: 10) == .success else {
                    reply("failure", [:], "The OpenTelemetry flush failed.")
                    return
                }
            }
            reply("success", [:], "")
        })
        return true
    }

    private func stop() {
        _ = processor?.shutdown(explicitTimeout: 10)
        processor = nil
        logger = nil
    }
}
