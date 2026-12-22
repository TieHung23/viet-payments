namespace VietPayments;

/// <summary>
/// A request for the current status of an order.
/// </summary>
public sealed record QueryPaymentRequest
{
    /// <summary>The merchant's order id.</summary>
    public required string OrderId { get; init; }

    /// <summary>
    /// When the payment was created: the stored <see cref="CreatePaymentResult.CreatedAt"/>.
    /// Required by some gateways (for example VNPay), ignored by the others.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; init; }
}
