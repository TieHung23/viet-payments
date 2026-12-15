namespace VietPayments.Momo.Models;

internal sealed record MomoQueryResponse : IMomoResponse
{
    public string? PartnerCode { get; init; }
    public string? RequestId { get; init; }
    public string? OrderId { get; init; }
    public string? ExtraData { get; init; }
    public long Amount { get; init; }
    public long TransId { get; init; }
    public string? PayType { get; init; }
    public int? ResultCode { get; init; }
    public IReadOnlyList<MomoRefundTransaction>? RefundTrans { get; init; }
    public string? Message { get; init; }
    public long ResponseTime { get; init; }
}

internal sealed record MomoRefundTransaction
{
    public string? OrderId { get; init; }
    public long Amount { get; init; }
    public int? ResultCode { get; init; }
    public long TransId { get; init; }
    public long CreatedTime { get; init; }
}
