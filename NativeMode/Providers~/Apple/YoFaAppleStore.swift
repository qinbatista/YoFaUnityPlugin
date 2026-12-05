import Foundation
import StoreKit

/// Add to UnityFramework in the exported project and forward the three store operations to handle.
@available(iOS 15.0, macOS 12.0, *)
@objc(YoFaAppleStore)
public final class YoFaAppleStore: NSObject {
    public typealias Reply = (String, NSDictionary, String) -> Void

    @objc(handle:arguments:reply:)
    public static func handle(_ operation: String, arguments: NSDictionary, reply: @escaping Reply) -> Bool {
        guard ["refreshStore", "purchase", "finishPurchase"].contains(operation) else { return false }
        let sku = arguments["productId"] as? String ?? ""
        let ids = arguments["productIds"] as? [String] ?? []
        let transactionID = arguments["transactionId"] as? String
        Task { @MainActor in
            do {
                switch operation {
                case "refreshStore":
                    let products = ids.isEmpty ? [] : try await Product.products(for: ids)
                    let rows = products.map(productRow)
                    var unfinished: [[String: String]] = []
                    for await verification in Transaction.unfinished {
                        if case .verified(let transaction) = verification {
                            unfinished.append(orderRow(transaction, jws: verification.jwsRepresentation))
                        }
                    }
                    let data = try refreshData(products: rows, unfinished: unfinished, appReceiptURL: Bundle.main.appStoreReceiptURL)
                    reply("success", data as NSDictionary, "")
                case "purchase":
                    guard let product = try await Product.products(for: [sku]).first(where: { $0.id == sku }) else {
                        reply("failure", [:], "StoreKit did not return the requested product.")
                        return
                    }
                    switch try await product.purchase() {
                    case .success(let verification):
                        let transaction = try verification.payloadValue
                        let order = orderRow(transaction, jws: verification.jwsRepresentation)
                        let data = try purchaseData(order: order, product: productRow(product), appReceipt: appReceipt(at: Bundle.main.appStoreReceiptURL))
                        reply("success", data as NSDictionary, "")
                    case .userCancelled: reply("cancelled", [:], "The player cancelled.")
                    case .pending: reply("pending", [:], "StoreKit is waiting for approval.")
                    @unknown default: reply("failure", [:], "Unknown StoreKit purchase result.")
                    }
                default:
                    for await verification in Transaction.unfinished {
                        if case .verified(let transaction) = verification, String(transaction.id) == transactionID, transaction.productID == sku {
                            await transaction.finish()
                            reply("success", ["productId": sku, "transactionId": String(transaction.id)], "")
                            return
                        }
                    }
                    reply("failure", [:], "No matching verified unfinished transaction.")
                }
            } catch { reply("failure", [:], error.localizedDescription) }
        }
        return true
    }

    private static func orderRow(_ transaction: Transaction, jws: String) -> [String: String] {
        ["productId": transaction.productID, "transactionId": String(transaction.id), "receipt": jws]
    }

    private static func productRow(_ product: Product) -> [String: String] {
        ["productId": product.id, "displayPrice": product.displayPrice, "displayName": product.displayName,
         "price": NSDecimalNumber(decimal: product.price).stringValue, "currencyCode": product.priceFormatStyle.currencyCode]
    }

    static func appReceipt(at url: URL?) -> String? {
        guard let url, let data = try? Data(contentsOf: url), !data.isEmpty else { return nil }
        return data.base64EncodedString()
    }

    static func purchaseData(order: [String: String], product: [String: String], appReceipt: String?) throws -> [String: String] {
        var row = order
        row["appReceipt"] = appReceipt
        var data = order
        data["transactionsJson"] = try json([row])
        data["productsJson"] = try json([product])
        return data
    }

    static func refreshData(products: [[String: String]], unfinished: [[String: String]], appReceiptURL: URL?) throws -> [String: String] {
        var data = ["productsJson": try json(products), "transactionsJson": try json(unfinished)]
        if !unfinished.isEmpty { data["receipt"] = appReceipt(at: appReceiptURL) }
        return data
    }

    private static func json(_ rows: [[String: String]]) throws -> String {
        String(decoding: try JSONSerialization.data(withJSONObject: rows), as: UTF8.self)
    }
}
