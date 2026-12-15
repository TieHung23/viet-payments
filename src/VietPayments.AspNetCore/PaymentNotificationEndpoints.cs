using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VietPayments.AspNetCore;

/// <summary>
/// Maps the server-to-server payment notification (IPN) endpoint.
/// </summary>
public static class PaymentNotificationEndpoints
{
    /// <summary>
    /// Maps a <c>POST</c> endpoint that receives JSON notifications from <paramref name="gateway"/>.
    /// It verifies the signature, checks the order id and amount through <see cref="IPaymentNotificationHandler"/>,
    /// then calls <see cref="IPaymentNotificationHandler.HandleAsync"/> for final results on orders that are not completed yet.
    /// </summary>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="pattern">The route, for example <c>"/payments/momo/ipn"</c>.</param>
    /// <param name="gateway">The name of a registered <see cref="IPaymentGateway"/>, for example <c>"momo"</c>.</param>
    /// <returns>The endpoint builder.</returns>
    public static IEndpointConventionBuilder MapPaymentNotification(this IEndpointRouteBuilder endpoints, string pattern, string gateway)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrEmpty(gateway);
        return endpoints.MapPost(pattern, context => HandleAsync(context, gateway));
    }

    // shortcut: replies follow MoMo (204 when handled); ZaloPay and VNPay expect JSON replies, add them with those gateways.
    internal static async Task HandleAsync(HttpContext context, string gatewayName)
    {
        var services = context.RequestServices;
        var gateway = services.GetServices<IPaymentGateway>().FirstOrDefault(g => g.Name == gatewayName)
            ?? throw new InvalidOperationException($"No IPaymentGateway named '{gatewayName}' is registered.");
        var handler = services.GetRequiredService<IPaymentNotificationHandler>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PaymentNotificationEndpoints).FullName!);
        var ct = context.RequestAborted;

        var data = await PaymentCallbackReader.ReadJsonAsync(context.Request, ct).ConfigureAwait(false);
        if (data is null)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var notification = gateway.VerifyCallback(data);
        if (!notification.IsValid)
        {
            logger.LogWarning("Rejected {Gateway} notification: {Error}", gatewayName, notification.Error);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var order = await handler.FindOrderAsync(gatewayName, notification.OrderId, ct).ConfigureAwait(false);
        if (order is null)
        {
            logger.LogWarning("{Gateway} notification for unknown order {OrderId}", gatewayName, notification.OrderId);
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (order.Amount != notification.Amount)
        {
            logger.LogWarning(
                "{Gateway} notification for order {OrderId} has amount {Amount}, expected {Expected}",
                gatewayName, notification.OrderId, notification.Amount, order.Amount);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // Pending or unknown results are not final: leave the order open so the final notification still applies.
        var isFinal = notification.Status is PaymentStatus.Success or PaymentStatus.Failed or PaymentStatus.Cancelled or PaymentStatus.Refunded;
        if (isFinal && !order.IsCompleted)
        {
            await handler.HandleAsync(gatewayName, notification, ct).ConfigureAwait(false);
        }

        logger.LogInformation(
            "{Gateway} notification for order {OrderId}: {Status} ({ProviderCode}), already completed: {AlreadyCompleted}",
            gatewayName, notification.OrderId, notification.Status, notification.ProviderCode, order.IsCompleted);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }
}
