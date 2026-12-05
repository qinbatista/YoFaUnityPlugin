#nullable enable
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaGames.Native.Server;

// Supply the resource and price from the server's catalog and the player's saved checkout quote.
public sealed record YoFaNativeEconomyQuote(string PurchaseId, string StoreProductId, int LocalCost,
    string LocalCurrency, string RewardCurrencyId, long RewardAmount);

public sealed record YoFaNativeEconomyGrant(string TransactionId, string CurrencyId, long Amount);

// Create one instance for the authenticated player on the receiving game's .NET server.
public sealed class YoFaNativeEconomy
{
    private static readonly HttpClient SharedClient = new(new HttpClientHandler { AllowAutoRedirect = false });
    private readonly HttpClient client;
    private readonly Uri playerUri;
    private readonly AuthenticationHeaderValue authorization;
    private readonly string applicationId;

    public YoFaNativeEconomy(Guid projectId, string applicationId, string playerId, string playerAccessToken)
        : this(projectId, applicationId, playerId, playerAccessToken, SharedClient) { }

    internal YoFaNativeEconomy(Guid projectId, string applicationId, string playerId, string playerAccessToken, HttpClient client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(playerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(playerAccessToken);
        if (projectId == Guid.Empty || playerId is "." or "..") throw new ArgumentException("Invalid Economy project or player.");
        playerUri = new Uri($"https://economy.services.api.unity.com/v2/projects/{projectId:D}/players/{Uri.EscapeDataString(playerId)}/");
        authorization = new AuthenticationHeaderValue("Bearer", playerAccessToken);
        this.applicationId = applicationId;
        this.client = client;
    }

    public Task<YoFaNativeEconomyGrant> RedeemGooglePlayAsync(YoFaNativeEconomyQuote quote, string transactionId,
        string transactionsJson, CancellationToken cancellation = default)
    {
        JsonElement row = FindOrder(quote, transactionId, transactionsJson);
        string purchaseData = RequiredString(row, "receipt");
        string signature = RequiredString(row, "purchaseDataSignature");
        using JsonDocument signed = JsonDocument.Parse(purchaseData);
        JsonElement purchase = signed.RootElement;
        string? token = purchase.TryGetProperty("token", out JsonElement value)
            ? value.GetString() : RequiredString(purchase, "purchaseToken");
        bool matchesProduct = purchase.TryGetProperty("productIds", out JsonElement products)
            ? products.EnumerateArray().Any(product => product.GetString() == quote.StoreProductId)
            : RequiredString(purchase, "productId") == quote.StoreProductId;
        if (token != transactionId || !matchesProduct || RequiredString(purchase, "packageName") != applicationId)
            throw new InvalidDataException("Play purchase proof identifies a different app or order.");
        return RedeemAsync("purchases/googleplaystore", quote, transactionId, new { id = quote.PurchaseId, purchaseData, purchaseDataSignature = signature,
            localCost = quote.LocalCost, localCurrency = quote.LocalCurrency }, cancellation);
    }

    public Task<YoFaNativeEconomyGrant> RedeemAppleAppStoreAsync(YoFaNativeEconomyQuote quote, string transactionId,
        string transactionsJson, string? sharedAppReceipt = null, CancellationToken cancellation = default)
    {
        JsonElement row = FindOrder(quote, transactionId, transactionsJson);
        string? receipt = row.TryGetProperty("appReceipt", out JsonElement own) ? own.GetString() : sharedAppReceipt;
        if (string.IsNullOrWhiteSpace(receipt))
            throw new InvalidDataException("The App Store app receipt is unavailable. Keep the transaction unfinished.");
        MatchAppleReceipt(Convert.FromBase64String(receipt), quote.StoreProductId, transactionId);
        return RedeemAsync("purchases/appleappstore", quote, transactionId, new { id = quote.PurchaseId, receipt,
            localCost = quote.LocalCost, localCurrency = quote.LocalCurrency }, cancellation);
    }

    public async Task<long> ReadBalanceAsync(string currencyId, CancellationToken cancellation = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currencyId);
        string path = "currencies";
        HashSet<string> cursors = new(StringComparer.Ordinal);
        while (true)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, new Uri(playerUri, path));
            JsonElement page = await SendAsync(request, cancellation);
            string? lastId = null;
            foreach (JsonElement balance in page.GetProperty("results").EnumerateArray())
            {
                lastId = RequiredString(balance, "currencyId");
                if (lastId == currencyId) return balance.GetProperty("balance").GetInt64();
            }
            if (!page.TryGetProperty("links", out JsonElement links) || links.ValueKind != JsonValueKind.Object ||
                !links.TryGetProperty("next", out JsonElement next) || string.IsNullOrEmpty(next.GetString()))
                throw new KeyNotFoundException("Economy did not return the requested currency.");
            if (lastId == null || !cursors.Add(lastId)) throw new InvalidDataException("Economy repeated a balance page.");
            path = "currencies?after=" + Uri.EscapeDataString(lastId);
        }
    }

    private async Task<YoFaNativeEconomyGrant> RedeemAsync(string path, YoFaNativeEconomyQuote quote, string transactionId,
        object purchase, CancellationToken cancellation)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(playerUri, path)) { Content = JsonContent.Create(purchase) };
        JsonElement redemption = await SendAsync(request, cancellation);
        if (RequiredString(redemption.GetProperty("verification"), "status") != "VALID")
            throw new InvalidDataException("Economy did not confirm a new grant. Reconcile the existing order.");
        long amount = 0;
        foreach (JsonElement currency in redemption.GetProperty("rewards").GetProperty("currency").EnumerateArray())
        {
            if (RequiredString(currency, "id") == quote.RewardCurrencyId)
                amount = checked(amount + currency.GetProperty("amount").GetInt64());
        }
        if (amount != quote.RewardAmount)
            throw new InvalidDataException("Economy accepted the purchase but reported a different grant. Reconcile this order.");
        return new YoFaNativeEconomyGrant(transactionId, quote.RewardCurrencyId, amount);
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        request.Headers.Authorization = authorization;
        using HttpResponseMessage response = await client.SendAsync(request, cancellation);
        response.EnsureSuccessStatusCode();
        using Stream stream = await response.Content.ReadAsStreamAsync(cancellation);
        using JsonDocument json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation);
        return json.RootElement.Clone();
    }

    // Correlate the CMS content before submitting the original receipt to Economy for signature verification.
    // The Apple redemption endpoint accepts an app receipt without a transaction selector.
    private void MatchAppleReceipt(byte[] receipt, string sku, string transactionId)
    {
        Asn1Tag explicitContent = new(TagClass.ContextSpecific, 0, isConstructed: true);
        AsnReader input = new(receipt, AsnEncodingRules.BER);
        AsnReader content = input.ReadSequence();
        input.ThrowIfNotEmpty();
        if (content.ReadObjectIdentifier() != "1.2.840.113549.1.7.2") throw new InvalidDataException("Expected a signed App Store receipt.");
        AsnReader wrapper = content.ReadSequence(explicitContent);
        content.ThrowIfNotEmpty();
        AsnReader signed = wrapper.ReadSequence();
        wrapper.ThrowIfNotEmpty();
        signed.ReadInteger();
        signed.ReadSetOf(skipSortOrderValidation: true);
        AsnReader encapsulated = signed.ReadSequence();
        if (encapsulated.ReadObjectIdentifier() != "1.2.840.113549.1.7.1") throw new InvalidDataException("Expected App Store receipt data.");
        AsnReader octets = encapsulated.ReadSequence(explicitContent);
        encapsulated.ThrowIfNotEmpty();
        byte[] payload = octets.ReadOctetString();
        octets.ThrowIfNotEmpty();
        string? bundle = null;
        string? matchedId = null;
        foreach ((int type, byte[] value) in ReceiptAttributes(payload))
        {
            if (type == 2) bundle = ReceiptString(value);
            if (type != 17) continue;
            string? product = null;
            string? id = null;
            foreach ((int field, byte[] bytes) in ReceiptAttributes(value))
            {
                if (field == 1702) product = ReceiptString(bytes);
                if (field == 1703) id = ReceiptString(bytes);
            }
            if (product != sku) continue;
            if (matchedId != null || string.IsNullOrEmpty(id))
                throw new InvalidDataException("Ambiguous Apple order. Reconcile by signed transaction ID.");
            matchedId = id;
        }
        if (bundle != applicationId || matchedId != transactionId)
            throw new InvalidDataException("App Store receipt identifies a different app or order.");
    }

    private static IEnumerable<(int, byte[])> ReceiptAttributes(byte[] encoded)
    {
        AsnReader reader = new(encoded, AsnEncodingRules.BER);
        AsnReader attributes = reader.ReadSetOf(skipSortOrderValidation: true);
        reader.ThrowIfNotEmpty();
        while (attributes.HasData)
        {
            AsnReader attribute = attributes.ReadSequence();
            int type = checked((int)attribute.ReadInteger());
            attribute.ReadInteger();
            byte[] value = attribute.ReadOctetString();
            attribute.ThrowIfNotEmpty();
            yield return (type, value);
        }
    }

    private static string ReceiptString(byte[] bytes) =>
        new AsnReader(bytes, AsnEncodingRules.BER).ReadCharacterString(UniversalTagNumber.UTF8String);

    private static JsonElement FindOrder(YoFaNativeEconomyQuote quote, string transactionId, string rows)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentException.ThrowIfNullOrWhiteSpace(quote.PurchaseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(quote.StoreProductId);
        ArgumentException.ThrowIfNullOrWhiteSpace(quote.RewardCurrencyId);
        if (quote.RewardAmount <= 0) throw new ArgumentOutOfRangeException(nameof(quote));
        ArgumentException.ThrowIfNullOrWhiteSpace(transactionId);
        if (quote.LocalCost < 0 || quote.LocalCurrency is not { Length: 3 } ||
            !quote.LocalCurrency.All(character => character is >= 'A' and <= 'Z'))
            throw new ArgumentException("Supply the checkout price in minor units and its ISO currency.");
        using JsonDocument list = JsonDocument.Parse(rows);
        JsonElement match = default;
        foreach (JsonElement row in list.RootElement.EnumerateArray())
        {
            if (RequiredString(row, "productId") != quote.StoreProductId || RequiredString(row, "transactionId") != transactionId) continue;
            if (match.ValueKind != JsonValueKind.Undefined) throw new InvalidDataException("The store returned duplicate rows for the order.");
            match = row;
        }
        if (match.ValueKind == JsonValueKind.Undefined) throw new InvalidDataException("The requested store order is missing.");
        return match.Clone();
    }

    private static string RequiredString(JsonElement row, string field)
    {
        if (row.TryGetProperty(field, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            string? text = value.GetString();
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        throw new InvalidDataException("Missing store field " + field + ".");
    }
}
