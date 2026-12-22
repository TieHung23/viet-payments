namespace VietPayments.Momo.Models;

internal sealed record MomoCreatePaymentResponse : IMomoResponse
{
    public string? Message { get; init; }
    public int? ResultCode { get; init; }
    public string? PayUrl { get; init; }
    public string? Deeplink { get; init; }
    public string? QrCodeUrl { get; init; }
}
