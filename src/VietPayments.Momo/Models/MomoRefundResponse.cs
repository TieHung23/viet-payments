namespace VietPayments.Momo.Models;

internal sealed record MomoRefundResponse : IMomoResponse
{
    public string? PartnerCode { get; init; }
    public string? OrderId { get; init; }
    public string? RequestId { get; init; }
    public long Amount { get; init; }
    public long TransId { get; init; }
    public int? ResultCode { get; init; }
    public string? Message { get; init; }
    public long ResponseTime { get; init; }
}
