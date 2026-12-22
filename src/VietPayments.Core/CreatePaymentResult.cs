using System.Diagnostics.CodeAnalysis;

namespace VietPayments;

/// <summary>
/// The result of creating a payment link.
/// A rejection by the gateway is returned here with <see cref="IsSuccess"/> set to <see langword="false"/>, not thrown.
/// </summary>
public sealed record CreatePaymentResult
{
    /// <summary>Whether the gateway accepted the request and returned a payment link.</summary>
    [MemberNotNullWhen(true, nameof(PayUrl))]
    public required bool IsSuccess { get; init; }

    /// <summary>The merchant's order id.</summary>
    public required string OrderId { get; init; }

    /// <summary>The URL to send the customer to. Set when <see cref="IsSuccess"/> is <see langword="true"/>.</summary>
    public string? PayUrl { get; init; }

    /// <summary>Data to render as a QR code, when the gateway provides it. This is not an image URL.</summary>
    public string? QrCodeUrl { get; init; }

    /// <summary>A link that opens the gateway's mobile app directly, when the gateway provides it.</summary>
    public string? DeepLink { get; init; }

    /// <summary>
    /// The creation time sent to the gateway, when the gateway needs it again to query or refund (for example VNPay).
    /// Store it with the order.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>The gateway's original result code.</summary>
    public string? ProviderCode { get; init; }

    /// <summary>The gateway's original message.</summary>
    public string? ProviderMessage { get; init; }

    /// <summary>The raw response body from the gateway.</summary>
    public required string RawResponse { get; init; }
}
