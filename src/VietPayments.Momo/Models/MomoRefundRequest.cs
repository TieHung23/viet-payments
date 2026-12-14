namespace VietPayments.Momo.Models;

// Body of POST /v2/gateway/api/refund. OrderId is the refund's own new id; TransId identifies the original payment.
internal sealed record MomoRefundRequest
{
    public required string PartnerCode { get; init; }
    public required string OrderId { get; init; }
    public required string RequestId { get; init; }
    public required long Amount { get; init; }
    public required long TransId { get; init; }
    public required string Lang { get; init; }
    public required string Description { get; init; }
    public required string Signature { get; init; }
}
