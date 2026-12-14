namespace VietPayments.Momo.Models;

// Body of POST /v2/gateway/api/query and /v2/gateway/api/refund/query.
internal sealed record MomoQueryRequest
{
    public required string PartnerCode { get; init; }
    public required string RequestId { get; init; }
    public required string OrderId { get; init; }
    public required string Lang { get; init; }
    public required string Signature { get; init; }
}
