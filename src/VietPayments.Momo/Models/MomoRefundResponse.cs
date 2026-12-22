namespace VietPayments.Momo.Models;

internal sealed record MomoRefundResponse : IMomoResponse
{
    public long Amount { get; init; }
    public long TransId { get; init; }
    public int? ResultCode { get; init; }
    public string? Message { get; init; }
}
