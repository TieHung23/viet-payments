namespace VietPayments;

/// <summary>
/// The status of a payment as reported by the gateway's query API.
/// </summary>
public sealed record PaymentStatusResult
{
    /// <summary>The merchant's order id.</summary>
    public required string OrderId { get; init; }

    /// <summary>The normalized status.</summary>
    public required PaymentStatus Status { get; init; }

    /// <summary>The amount in VND reported by the gateway, when available.</summary>
    public long? Amount { get; init; }

    /// <summary>The gateway's transaction id, when the payment reached the gateway.</summary>
    public string? TransactionId { get; init; }

    /// <summary>The gateway's original result code.</summary>
    public string? ProviderCode { get; init; }

    /// <summary>The gateway's original message.</summary>
    public string? ProviderMessage { get; init; }

    /// <summary>The raw response body from the gateway.</summary>
    public required string RawResponse { get; init; }
}
