namespace VietPayments;

/// <summary>
/// A request to refund all or part of a successful payment.
/// </summary>
public sealed record RefundRequest
{
    /// <summary>The merchant's order id of the original payment.</summary>
    public required string OrderId { get; init; }

    /// <summary>The gateway's transaction id of the original payment.</summary>
    public required string TransactionId { get; init; }

    /// <summary>
    /// The merchant's unique id for this refund. Reuse the same id when retrying after an exception or an unclear result,
    /// so the gateway does not refund twice. Use a new id only after <see cref="PaymentStatus.Failed"/>.
    /// </summary>
    public required string RefundId { get; init; }

    /// <summary>The amount to refund in VND. Less than the paid amount for a partial refund.</summary>
    public required long Amount { get; init; }

    /// <summary>
    /// The amount of the original payment in VND, used to tell a full refund from a partial one.
    /// Required by some gateways (for example VNPay), ignored by the others.
    /// </summary>
    public long? PaymentAmount { get; init; }

    /// <summary>
    /// When the original payment was created: the stored <see cref="CreatePaymentResult.CreatedAt"/>.
    /// Required by some gateways (for example VNPay), ignored by the others.
    /// </summary>
    public DateTimeOffset? PaymentCreatedAt { get; init; }

    /// <summary>The reason for the refund.</summary>
    public string? Description { get; init; }
}
