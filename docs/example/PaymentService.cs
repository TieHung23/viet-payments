using VietPayments;
using VietPayments.AspNetCore;

namespace Payments;

/// <summary>An order as the payment code sees it. The id is sent to the gateway: letters, digits, '-', '_' and '.', at most 100 characters.</summary>
public sealed record PayableOrder(
    string Id, long Amount, PaymentStatus Status, string? Gateway = null, string? TransactionId = null, DateTimeOffset? PaymentCreatedAt = null);

/// <summary>The only part to write for your database.</summary>
public interface IOrderStore
{
    Task<PayableOrder?> FindAsync(string orderId, CancellationToken ct);

    /// <summary>Records which gateway the order was sent to, and the creation time VNPay needs again to query or refund.</summary>
    Task SavePaymentAsync(string orderId, string gateway, DateTimeOffset? createdAt, CancellationToken ct);

    /// <summary>
    /// Sets the final status, only if the order is still pending. Do it in one statement
    /// (UPDATE ... WHERE id = @id AND status = 'Pending'): the same result can arrive twice at once.
    /// </summary>
    Task CompleteAsync(string orderId, PaymentStatus status, string? transactionId, CancellationToken ct);
}

public sealed class PaymentService(IEnumerable<IPaymentGateway> gateways, IOrderStore orders, ILogger<PaymentService> logger)
    : IPaymentNotificationHandler
{
    /// <summary>Creates a payment link. The amount comes from the stored order, never from the browser.</summary>
    /// <exception cref="InvalidOperationException">The gateway has no credentials, or the order cannot be paid.</exception>
    /// <exception cref="PaymentGatewayException">The gateway could not be reached.</exception>
    public async Task<CreatePaymentResult> CreateAsync(string orderId, string gatewayName, string? clientIp, CancellationToken ct = default)
    {
        var gateway = Gateway(gatewayName);
        var order = await orders.FindAsync(orderId, ct);

        // One payment per order id. To let a customer try again, use a new id.
        if (order is not { Status: PaymentStatus.Pending, Gateway: null })
        {
            throw new InvalidOperationException($"Order '{orderId}' does not exist or already has a payment.");
        }

        var payment = await gateway.CreatePaymentAsync(
            new CreatePaymentRequest
            {
                OrderId = order.Id,
                Amount = order.Amount,
                Description = $"Thanh toán đơn hàng {order.Id}",
                ClientIpAddress = clientIp,
            },
            ct);
        if (payment.IsSuccess)
        {
            await orders.SavePaymentAsync(order.Id, gatewayName, payment.CreatedAt, ct);
        }

        return payment;
    }

    /// <summary>
    /// Handles the customer coming back. The redirect is not proof of payment, so this asks the gateway.
    /// Returns null when the signature is wrong or the order is unknown.
    /// </summary>
    public async Task<PayableOrder?> HandleReturnAsync(string gatewayName, IReadOnlyDictionary<string, string> query, CancellationToken ct = default)
    {
        var redirect = Gateway(gatewayName).VerifyCallback(query);
        return redirect.IsValid ? await RefreshAsync(redirect.OrderId, ct) : null;
    }

    /// <summary>
    /// Asks the gateway about a pending order and stores a final answer. An IPN may never arrive,
    /// so also call this from a scheduled job for orders that stay pending.
    /// </summary>
    public async Task<PayableOrder?> RefreshAsync(string orderId, CancellationToken ct = default)
    {
        var order = await orders.FindAsync(orderId, ct);
        if (order is not { Status: PaymentStatus.Pending, Gateway: { } gatewayName })
        {
            return order;
        }

        try
        {
            var result = await Gateway(gatewayName).QueryAsync(new QueryPaymentRequest { OrderId = order.Id, CreatedAt = order.PaymentCreatedAt }, ct);
            var isFinal = result.Status is PaymentStatus.Success or PaymentStatus.Failed or PaymentStatus.Cancelled;
            var amountMatches = result.Amount == order.Amount || (result.Amount is null && result.Status != PaymentStatus.Success);
            if (isFinal && amountMatches)
            {
                await orders.CompleteAsync(order.Id, result.Status, result.TransactionId, ct);
            }
            else if (result.Status != PaymentStatus.Pending)
            {
                logger.LogWarning(
                    "Order {OrderId} needs a manual check: {Gateway} answered {Status} ({ProviderCode}), amount {Amount}",
                    order.Id, gatewayName, result.Status, result.ProviderCode, result.Amount);
            }
        }
        catch (PaymentGatewayException ex)
        {
            // The customer may already have paid: keep the order pending instead of failing it.
            logger.LogWarning(ex, "Could not query order {OrderId}", order.Id);
        }

        return await orders.FindAsync(orderId, ct);
    }

    /// <summary>
    /// Refunds all or part of a paid order. The refund id is yours to choose, at most 32 characters (VNPay's limit). The money may already
    /// be refunded when the result is Unknown or an exception is thrown: retry those with the same id. Use a new id only after Failed.
    /// Only call this for staff who are allowed to refund.
    /// </summary>
    public async Task<RefundResult> RefundAsync(string orderId, string refundId, long amount, CancellationToken ct = default)
    {
        var order = await orders.FindAsync(orderId, ct);
        if (order is not { Status: PaymentStatus.Success, Gateway: { } gatewayName, TransactionId: { } transactionId })
        {
            throw new InvalidOperationException($"Order '{orderId}' does not exist or is not paid.");
        }

        return await Gateway(gatewayName).RefundAsync(
            new RefundRequest
            {
                OrderId = order.Id,
                TransactionId = transactionId,
                RefundId = refundId,
                Amount = amount,
                PaymentAmount = order.Amount,
                PaymentCreatedAt = order.PaymentCreatedAt,
                Description = $"Hoàn tiền đơn hàng {order.Id}",
            },
            ct);
    }

    // The library calls these two for an IPN, after it has verified the signature. It compares the amount itself.
    async Task<PaymentOrder?> IPaymentNotificationHandler.FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
        await orders.FindAsync(orderId, ct) is { } order && order.Gateway == gateway
            ? new PaymentOrder(order.Amount, order.Status != PaymentStatus.Pending)
            : null;

    Task IPaymentNotificationHandler.HandleAsync(string gateway, CallbackVerificationResult notification, CancellationToken ct) =>
        orders.CompleteAsync(notification.OrderId!, notification.Status, notification.TransactionId, ct);

    private IPaymentGateway Gateway(string name) =>
        gateways.FirstOrDefault(g => g.Name == name)
        ?? throw new InvalidOperationException($"Payment gateway '{name}' is unknown or has no credentials.");
}
