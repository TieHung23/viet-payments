using System.Net;
using VietPayments.Signing;

namespace VietPayments.VnPay.Signing;

// Builds VNPay signature strings. See docs/gateways/vnpay.md.
internal static class VnPaySignature
{
    internal static readonly string[] QueryFields =
    [
        "vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_TxnRef",
        "vnp_TransactionDate", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo",
    ];

    internal static readonly string[] QueryResponseFields =
    [
        "vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode", "vnp_TxnRef", "vnp_Amount", "vnp_BankCode",
        "vnp_PayDate", "vnp_TransactionNo", "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo", "vnp_PromotionCode", "vnp_PromotionAmount",
    ];

    internal static readonly string[] RefundFields =
    [
        "vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_TransactionType", "vnp_TxnRef", "vnp_Amount",
        "vnp_TransactionNo", "vnp_TransactionDate", "vnp_CreateBy", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo",
    ];

    internal static readonly string[] RefundResponseFields =
    [
        "vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode", "vnp_TxnRef", "vnp_Amount", "vnp_BankCode",
        "vnp_PayDate", "vnp_TransactionNo", "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo",
    ];

    // Payment URL, IPN and return URL: non-empty vnp_ fields sorted by name, values URL-encoded with '+' for spaces.
    public static string UrlRaw(IEnumerable<KeyValuePair<string, string>> fields) => string.Join('&', fields
        .Where(f => f.Key.StartsWith("vnp_", StringComparison.Ordinal)
            && f.Key is not ("vnp_SecureHash" or "vnp_SecureHashType")
            && !string.IsNullOrEmpty(f.Value))
        .OrderBy(f => f.Key, StringComparer.Ordinal)
        .Select(f => $"{WebUtility.UrlEncode(f.Key)}={WebUtility.UrlEncode(f.Value)}"));

    // Query and refund API: raw values in a fixed order. A missing field counts as empty.
    public static string ApiRaw(IReadOnlyDictionary<string, string> fields, string[] order) =>
        string.Join('|', order.Select(name => fields.GetValueOrDefault(name, "")));

    public static string Sign(string hashSecret, string raw) => PaymentSignature.HmacSha512Hex(hashSecret, raw);
}
