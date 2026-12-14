namespace VietPayments;

/// <summary>
/// A request to create a payment link with any gateway.
/// </summary>
public sealed record CreatePaymentRequest
{
    /// <summary>The merchant's unique order id.</summary>
    public required string OrderId { get; init; }

    /// <summary>The amount in VND, without any gateway-specific scaling.</summary>
    public required long Amount { get; init; }

    /// <summary>A short description of the order shown to the customer.</summary>
    public required string Description { get; init; }

    /// <summary>
    /// Where the customer's browser is sent after paying. Overrides the gateway options when set.
    /// This redirect is not a source of truth for the payment status.
    /// </summary>
    public Uri? ReturnUrl { get; init; }

    /// <summary>
    /// Where the gateway sends the server-to-server notification (IPN/callback).
    /// Overrides the gateway options when set. Ignored by gateways that configure it in their portal.
    /// </summary>
    public Uri? NotifyUrl { get; init; }

    /// <summary>The customer's IP address. Required by some gateways (for example VNPay).</summary>
    public string? ClientIpAddress { get; init; }
}
