using Microsoft.EntityFrameworkCore;
using VietPayments;

namespace Payments;

public sealed class Order
{
    public string Id { get; set; } = $"DH{Guid.NewGuid():N}";
    public long Amount { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? Gateway { get; set; }
    public string? TransactionId { get; set; }
    public DateTimeOffset? PaymentCreatedAt { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
}

public sealed class EfOrderStore(ShopDb db) : IOrderStore
{
    public Task<PayableOrder?> FindAsync(string orderId, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == orderId)
            .Select(o => new PayableOrder(o.Id, o.Amount, o.Status, o.Gateway, o.TransactionId, o.PaymentCreatedAt))
            .SingleOrDefaultAsync(ct);

    public Task SavePaymentAsync(string orderId, string gateway, DateTimeOffset? createdAt, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Gateway, gateway).SetProperty(o => o.PaymentCreatedAt, createdAt), ct);

    // One UPDATE with the status in its WHERE clause: only the first of two simultaneous results changes the row.
    public Task CompleteAsync(string orderId, PaymentStatus status, string? transactionId, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == orderId && o.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status).SetProperty(o => o.TransactionId, transactionId), ct);
}
