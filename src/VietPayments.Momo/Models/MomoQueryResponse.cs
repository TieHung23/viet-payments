namespace VietPayments.Momo.Models;

internal sealed record MomoQueryResponse : IMomoResponse
{
    public long Amount { get; init; }
    public long TransId { get; init; }
    public int? ResultCode { get; init; }
    public IReadOnlyList<MomoRefundTransaction>? RefundTrans { get; init; }
    public string? Message { get; init; }
}

internal sealed record MomoRefundTransaction
{
    public long Amount { get; init; }
    public int? ResultCode { get; init; }
}
