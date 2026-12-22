using Microsoft.EntityFrameworkCore;
using VietPayments;

namespace Payments;

// Asks the gateways about orders that are still pending, for customers who paid but never came back and whose IPN got lost.
public sealed class PendingPaymentsJob(IServiceScopeFactory scopes, ILogger<PendingPaymentsJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ShopDb>();
                var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();

                // Orders older than a day stay pending: check those by hand.
                var newest = DateTime.UtcNow.AddMinutes(-15);
                var oldest = DateTime.UtcNow.AddDays(-1);
                var ids = await db.Orders
                    .Where(o => o.Status == PaymentStatus.Pending && o.Gateway != null && o.CreatedAtUtc < newest && o.CreatedAtUtc > oldest)
                    .Select(o => o.Id)
                    .ToListAsync(stoppingToken);
                foreach (var id in ids)
                {
                    await payments.RefreshAsync(id, stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Checking pending payments failed; trying again in 5 minutes");
            }
        }
    }
}
