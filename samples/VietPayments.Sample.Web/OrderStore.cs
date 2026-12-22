using System.Collections.Concurrent;
using VietPayments;
using VietPayments.AspNetCore;

namespace VietPayments.Sample.Web;

internal sealed record Order(string Id, long Amount, PaymentStatus Status, string? TransactionId, DateTimeOffset? PaymentCreatedAt)
{
    public bool IsCompleted => Status != PaymentStatus.Pending;
}

// In-memory stand-in for the application's database.
internal sealed class OrderStore : IPaymentNotificationHandler
{
    private readonly ConcurrentDictionary<string, Order> _orders = new();

    public Order Create(long amount)
    {
        var order = new Order($"DH{Guid.NewGuid():N}", amount, PaymentStatus.Pending, null, null);
        _orders[order.Id] = order;
        return order;
    }

    // Conditional like the update below, so it cannot undo an IPN that arrived first.
    public void SetPaymentCreatedAt(string id, DateTimeOffset? createdAt)
    {
        while (_orders.TryGetValue(id, out var current) && !_orders.TryUpdate(id, current with { PaymentCreatedAt = createdAt }, current))
        {
        }
    }

    public Order? Get(string id) => _orders.GetValueOrDefault(id);

    public Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
        Task.FromResult(_orders.TryGetValue(orderId, out var order) ? new PaymentOrder(order.Amount, order.IsCompleted) : null);

    public Task HandleAsync(string gateway, CallbackVerificationResult notification, CancellationToken ct)
    {
        Complete(notification.OrderId!, notification.Status, notification.TransactionId);
        return Task.CompletedTask;
    }

    // For results from the query API, when no IPN arrived. A success must report the order's amount.
    public void ApplyQuery(PaymentStatusResult result)
    {
        var isFinal = result.Status is PaymentStatus.Success or PaymentStatus.Failed or PaymentStatus.Cancelled;
        if (isFinal && Get(result.OrderId) is { } order
            && (result.Amount == order.Amount || (result.Amount is null && result.Status != PaymentStatus.Success)))
        {
            Complete(order.Id, result.Status, result.TransactionId);
        }
    }

    private void Complete(string id, PaymentStatus status, string? transactionId)
    {
        // Update only if the order is still open, so two copies of the same result cannot both apply.
        // A database would do this in one conditional UPDATE ... WHERE status = 'Pending'.
        while (_orders.TryGetValue(id, out var current) && !current.IsCompleted
            && !_orders.TryUpdate(current.Id, current with { Status = status, TransactionId = transactionId }, current))
        {
        }
    }
}
