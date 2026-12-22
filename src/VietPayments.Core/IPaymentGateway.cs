namespace VietPayments;

/// <summary>
/// Operations shared by all payment gateways, so an application can switch or add gateways
/// without changing its business code.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>The gateway name: <c>"momo"</c>, <c>"zalopay"</c> or <c>"vnpay"</c>.</summary>
    string Name { get; }

    /// <summary>Creates a payment link for an order.</summary>
    /// <param name="request">The order to pay.</param>
    /// <param name="ct">A token to cancel the call.</param>
    /// <returns>The payment link, or the gateway's rejection.</returns>
    /// <exception cref="PaymentGatewayException">The gateway could not be reached or its response could not be read.</exception>
    Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default);

    /// <summary>Asks the gateway for the current status of an order.</summary>
    /// <param name="request">The order to look up.</param>
    /// <param name="ct">A token to cancel the call.</param>
    /// <returns>The status reported by the gateway.</returns>
    /// <exception cref="PaymentGatewayException">The gateway could not be reached or its response could not be read.</exception>
    Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default);

    /// <summary>Refunds all or part of a successful payment.</summary>
    /// <param name="request">The refund to make.</param>
    /// <param name="ct">A token to cancel the call.</param>
    /// <returns>The refund status, or the gateway's rejection.</returns>
    /// <exception cref="PaymentGatewayException">The gateway could not be reached or its response could not be read.</exception>
    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default);

    /// <summary>
    /// Verifies the signature of a callback/IPN or return URL before any of its fields are used.
    /// </summary>
    /// <param name="data">The callback fields as received, with values in their original text form.</param>
    /// <returns>The verified data, or why verification failed.</returns>
    CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data);
}
