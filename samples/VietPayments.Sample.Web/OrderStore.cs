using System.Collections.Concurrent;
using VietPayments;
using VietPayments.AspNetCore;

namespace VietPayments.Sample.Web;

internal sealed record Order(string Id, long Amount, PaymentStatus Status, string? TransactionId)
{
    public bool IsCompleted => Status != PaymentStatus.Pending;
}

// In-memory stand-in for the application's database.
internal sealed class OrderStore : IPaymentNotificationHandler
{
    private readonly ConcurrentDictionary<string, Order> _orders = new();

    public Order Create(long amount)
    {
        var order = new Order($"DH{Guid.NewGuid():N}", amount, PaymentStatus.Pending, null);
        _orders[order.Id] = order;
        return order;
    }

    public Order? Get(string id) => _orders.GetValueOrDefault(id);

    public Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
        Task.FromResult(_orders.TryGetValue(orderId, out var order) ? new PaymentOrder(order.Amount, order.IsCompleted) : null);

    public Task HandleAsync(string gateway, CallbackVerificationResult notification, CancellationToken ct)
    {
        // Update only if the order is still open, so two copies of the same IPN cannot both apply.
        // A database would do this in one conditional UPDATE ... WHERE status = 'Pending'.
        if (_orders.TryGetValue(notification.OrderId!, out var current) && !current.IsCompleted)
        {
            _orders.TryUpdate(current.Id, current with { Status = notification.Status, TransactionId = notification.TransactionId }, current);
        }

        return Task.CompletedTask;
    }
}
