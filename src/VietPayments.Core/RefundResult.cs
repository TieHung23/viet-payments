namespace VietPayments;

/// <summary>
/// The result of a refund request. A rejection by the gateway is returned here, not thrown.
/// </summary>
public sealed record RefundResult
{
    /// <summary>The merchant's refund id.</summary>
    public required string RefundId { get; init; }

    /// <summary>
    /// The normalized status of the refund itself:
    /// <see cref="PaymentStatus.Success"/>, <see cref="PaymentStatus.Pending"/>, <see cref="PaymentStatus.Failed"/>,
    /// or <see cref="PaymentStatus.Unknown"/> when the money may have been refunded: check before refunding again.
    /// </summary>
    public required PaymentStatus Status { get; init; }

    /// <summary>The refunded amount in VND reported by the gateway, when available.</summary>
    public long? Amount { get; init; }

    /// <summary>The gateway's transaction id for the refund, when available.</summary>
    public string? TransactionId { get; init; }

    /// <summary>The gateway's original result code.</summary>
    public string? ProviderCode { get; init; }

    /// <summary>The gateway's original message.</summary>
    public string? ProviderMessage { get; init; }

    /// <summary>The raw response body from the gateway.</summary>
    public required string RawResponse { get; init; }
}
