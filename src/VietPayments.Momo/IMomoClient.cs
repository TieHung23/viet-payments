namespace VietPayments.Momo;

/// <summary>
/// The MoMo gateway (API v2, one-time <c>captureWallet</c> payments).
/// Resolve this interface to use MoMo specifically, or <see cref="IPaymentGateway"/> to stay gateway-agnostic.
/// </summary>
public interface IMomoClient : IPaymentGateway;
