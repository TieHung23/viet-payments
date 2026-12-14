namespace VietPayments;

/// <summary>
/// Thrown for communication or configuration errors with a gateway, such as a network failure,
/// an unexpected HTTP status or an unreadable response.
/// Business outcomes, such as a failed or rejected transaction, are returned in results instead.
/// </summary>
public class PaymentGatewayException : Exception
{
    /// <summary>Creates a new exception.</summary>
    /// <param name="gateway">The gateway name, for example <c>"momo"</c>.</param>
    /// <param name="message">The error message.</param>
    /// <param name="providerCode">The gateway's original code, when there is one.</param>
    /// <param name="innerException">The underlying exception, when there is one.</param>
    public PaymentGatewayException(string gateway, string message, string? providerCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Gateway = gateway;
        ProviderCode = providerCode;
    }

    /// <summary>The gateway name, for example <c>"momo"</c>.</summary>
    public string Gateway { get; }

    /// <summary>The gateway's original code, when there is one.</summary>
    public string? ProviderCode { get; }
}
