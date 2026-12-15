namespace VietPayments.AspNetCore;

/// <summary>
/// The application's side of payment notifications. Register an implementation in DI before mapping
/// <see cref="PaymentNotificationEndpoints.MapPaymentNotification"/>.
/// </summary>
public interface IPaymentNotificationHandler
{
    /// <summary>
    /// Looks up the order a verified notification refers to. The endpoint rejects the notification
    /// when this returns <see langword="null"/> or when the amounts differ.
    /// </summary>
    /// <param name="gateway">The gateway name, for example <c>"momo"</c>.</param>
    /// <param name="orderId">The order id from the notification.</param>
    /// <param name="ct">A token to cancel the lookup.</param>
    /// <returns>The order as stored by the application, or <see langword="null"/> when it does not exist.</returns>
    Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct);

    /// <summary>
    /// Applies a verified notification whose order id and amount match an order that is not completed yet.
    /// Only final results are passed: <see cref="PaymentStatus.Success"/>, <see cref="PaymentStatus.Failed"/>,
    /// <see cref="PaymentStatus.Cancelled"/> or <see cref="PaymentStatus.Refunded"/>.
    /// Gateways retry notifications, and two copies can arrive at the same time: make the update
    /// conditional on the order still being open (for example in a single database statement).
    /// </summary>
    /// <param name="gateway">The gateway name, for example <c>"momo"</c>.</param>
    /// <param name="notification">The verified notification, with its normalized status.</param>
    /// <param name="ct">A token to cancel the update.</param>
    /// <returns>A task that completes when the order is updated.</returns>
    Task HandleAsync(string gateway, CallbackVerificationResult notification, CancellationToken ct);
}

/// <summary>An order as stored by the application.</summary>
/// <param name="Amount">The amount the customer must pay, in VND.</param>
/// <param name="IsCompleted">
/// Whether the order already reached a final state. Repeated notifications for it are acknowledged without calling
/// <see cref="IPaymentNotificationHandler.HandleAsync"/> again.
/// </param>
public sealed record PaymentOrder(long Amount, bool IsCompleted);
