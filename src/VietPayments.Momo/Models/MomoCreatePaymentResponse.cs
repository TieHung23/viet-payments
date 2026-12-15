namespace VietPayments.Momo.Models;

internal sealed record MomoCreatePaymentResponse : IMomoResponse
{
    public string? PartnerCode { get; init; }
    public string? RequestId { get; init; }
    public string? OrderId { get; init; }
    public long Amount { get; init; }
    public long ResponseTime { get; init; }
    public string? Message { get; init; }
    public int? ResultCode { get; init; }
    public string? PayUrl { get; init; }
    public string? Deeplink { get; init; }
    public string? QrCodeUrl { get; init; }
    public string? DeeplinkMiniApp { get; init; }
}
