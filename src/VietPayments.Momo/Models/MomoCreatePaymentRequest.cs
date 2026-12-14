namespace VietPayments.Momo.Models;

// Body of POST /v2/gateway/api/create. accessKey is part of the signature but never sent.
internal sealed record MomoCreatePaymentRequest
{
    public required string PartnerCode { get; init; }
    public required string RequestId { get; init; }
    public required long Amount { get; init; }
    public required string OrderId { get; init; }
    public required string OrderInfo { get; init; }
    public required string RedirectUrl { get; init; }
    public required string IpnUrl { get; init; }
    public required string RequestType { get; init; }
    public required string ExtraData { get; init; }
    public required string Lang { get; init; }
    public required string Signature { get; init; }
}
