using System.Collections.Concurrent;
using VietPayments;

namespace Payments;

// For the tutorial only: orders disappear when the application stops. Use your database in a real application.
public sealed class InMemoryOrderStore : IOrderStore
{
    private readonly ConcurrentDictionary<string, PayableOrder> _orders = new();

    public PayableOrder Create(long amount)
    {
        var order = new PayableOrder($"DH{Guid.NewGuid():N}", amount, PaymentStatus.Pending);
        _orders[order.Id] = order;
        return order;
    }

    public Task<PayableOrder?> FindAsync(string orderId, CancellationToken ct) =>
        Task.FromResult(_orders.GetValueOrDefault(orderId));

    public Task SavePaymentAsync(string orderId, string gateway, DateTimeOffset? createdAt, CancellationToken ct) =>
        UpdateIfPending(orderId, order => order with { Gateway = gateway, PaymentCreatedAt = createdAt });

    public Task CompleteAsync(string orderId, PaymentStatus status, string? transactionId, CancellationToken ct) =>
        UpdateIfPending(orderId, order => order with { Status = status, TransactionId = transactionId });

    // Tries again when another request changed the order in between.
    private Task UpdateIfPending(string orderId, Func<PayableOrder, PayableOrder> update)
    {
        while (_orders.TryGetValue(orderId, out var order) && order.Status == PaymentStatus.Pending
            && !_orders.TryUpdate(orderId, update(order), order))
        {
        }

        return Task.CompletedTask;
    }
}
