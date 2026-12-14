namespace VietPayments;

/// <summary>
/// Normalized status of a payment or refund, shared by all gateways.
/// The gateway's original code is always kept in the result's <c>ProviderCode</c>.
/// </summary>
public enum PaymentStatus
{
    /// <summary>The transaction has not reached a final state yet.</summary>
    Pending,

    /// <summary>The transaction completed successfully.</summary>
    Success,

    /// <summary>The transaction failed.</summary>
    Failed,

    /// <summary>The transaction was cancelled by the user, the merchant or the gateway.</summary>
    Cancelled,

    /// <summary>The payment was refunded.</summary>
    Refunded,

    /// <summary>The gateway returned a code this library does not recognize.</summary>
    Unknown,
}
