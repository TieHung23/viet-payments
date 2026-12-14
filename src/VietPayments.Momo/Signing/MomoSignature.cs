using System.Globalization;
using System.Text;
using VietPayments.Momo.Models;
using VietPayments.Signing;

namespace VietPayments.Momo.Signing;

// Builds MoMo signature strings: key=value pairs joined with '&', in the fixed order of each API,
// raw values (no URL encoding). See docs/gateways/momo.md.
internal static class MomoSignature
{
    // IPN and redirect fields after accessKey, in signature order.
    internal static readonly string[] IpnFields =
    [
        "amount", "extraData", "message", "orderId", "orderInfo", "orderType",
        "partnerCode", "payType", "requestId", "responseTime", "resultCode", "transId",
    ];

    public static string CreateRaw(string accessKey, MomoCreatePaymentRequest r) => Join(
        accessKey,
        ("amount", Number(r.Amount)),
        ("extraData", r.ExtraData),
        ("ipnUrl", r.IpnUrl),
        ("orderId", r.OrderId),
        ("orderInfo", r.OrderInfo),
        ("partnerCode", r.PartnerCode),
        ("redirectUrl", r.RedirectUrl),
        ("requestId", r.RequestId),
        ("requestType", r.RequestType));

    // Same format for /query and /refund/query.
    public static string QueryRaw(string accessKey, MomoQueryRequest r) => Join(
        accessKey,
        ("orderId", r.OrderId),
        ("partnerCode", r.PartnerCode),
        ("requestId", r.RequestId));

    public static string RefundRaw(string accessKey, MomoRefundRequest r) => Join(
        accessKey,
        ("amount", Number(r.Amount)),
        ("description", r.Description),
        ("orderId", r.OrderId),
        ("partnerCode", r.PartnerCode),
        ("requestId", r.RequestId),
        ("transId", Number(r.TransId)));

    // Returns null when a signed field is missing: such a callback can never be valid.
    public static string? IpnRaw(string accessKey, IReadOnlyDictionary<string, string> data)
    {
        var pairs = new (string Key, string Value)[IpnFields.Length];
        for (var i = 0; i < IpnFields.Length; i++)
        {
            if (!data.TryGetValue(IpnFields[i], out var value))
            {
                return null;
            }

            pairs[i] = (IpnFields[i], value);
        }

        return Join(accessKey, pairs);
    }

    public static string Sign(string secretKey, string raw) => PaymentSignature.HmacSha256Hex(secretKey, raw);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Join(string accessKey, params (string Key, string Value)[] pairs)
    {
        var sb = new StringBuilder("accessKey=").Append(accessKey);
        foreach (var (key, value) in pairs)
        {
            sb.Append('&').Append(key).Append('=').Append(value);
        }

        return sb.ToString();
    }
}
