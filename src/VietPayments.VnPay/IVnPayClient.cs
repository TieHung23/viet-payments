namespace VietPayments.VnPay;

/// <summary>
/// The VNPay gateway (PAY v2.1.0).
/// Resolve this interface to use VNPay specifically, or <see cref="IPaymentGateway"/> to stay gateway-agnostic.
/// </summary>
/// <remarks>
/// VNPay needs <see cref="CreatePaymentRequest.ClientIpAddress"/> to create a payment, and the stored
/// <see cref="CreatePaymentResult.CreatedAt"/> to query or refund it. The IPN URL is registered with VNPay,
/// so <see cref="CreatePaymentRequest.NotifyUrl"/> is ignored.
/// </remarks>
public interface IVnPayClient : IPaymentGateway;
