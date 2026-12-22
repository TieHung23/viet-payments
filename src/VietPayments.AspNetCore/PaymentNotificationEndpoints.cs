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
    private const string VnPay = "vnpay";

    private enum Outcome
    {
        Handled,
        AlreadyCompleted,
        Invalid,
        OrderNotFound,
        AmountMismatch,
    }

    /// <summary>
    /// Maps the endpoint that receives notifications from <paramref name="gateway"/>, with the method and replies
    /// that gateway expects: <c>GET</c> with an <c>RspCode</c> JSON reply for VNPay, <c>POST</c> JSON otherwise.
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
        return gateway == VnPay
            ? endpoints.MapGet(pattern, HandleVnPayAsync)
            : endpoints.MapPost(pattern, context => HandleAsync(context, gateway));
    }

    // shortcut: replies follow MoMo (204 when handled); ZaloPay expects its own JSON reply, add it with that gateway.
    internal static async Task HandleAsync(HttpContext context, string gatewayName)
    {
        var data = await PaymentCallbackReader.ReadJsonAsync(context.Request, context.RequestAborted).ConfigureAwait(false);
        var outcome = data is null ? Outcome.Invalid : await ProcessAsync(context, gatewayName, data).ConfigureAwait(false);
        context.Response.StatusCode = outcome switch
        {
            Outcome.Handled or Outcome.AlreadyCompleted => StatusCodes.Status204NoContent,
            Outcome.OrderNotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };
    }

    // VNPay reads RspCode, not the HTTP status: 00 and 02 end the flow, anything else makes it retry.
    internal static async Task HandleVnPayAsync(HttpContext context)
    {
        string reply;
        try
        {
            reply = await ProcessAsync(context, VnPay, PaymentCallbackReader.ReadQuery(context.Request)).ConfigureAwait(false) switch
            {
                Outcome.Handled => """{"RspCode":"00","Message":"Confirm Success"}""",
                Outcome.AlreadyCompleted => """{"RspCode":"02","Message":"Order already confirmed"}""",
                Outcome.OrderNotFound => """{"RspCode":"01","Message":"Order not found"}""",
                Outcome.AmountMismatch => """{"RspCode":"04","Message":"Invalid amount"}""",
                _ => """{"RspCode":"97","Message":"Invalid signature"}""",
            };
        }
        catch (Exception ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            Logger(context).LogError(ex, "Handling a {Gateway} notification failed", VnPay);
            reply = """{"RspCode":"99","Message":"Unknown error"}""";
        }

        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(reply, context.RequestAborted).ConfigureAwait(false);
    }

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PaymentNotificationEndpoints).FullName!);

    private static async Task<Outcome> ProcessAsync(HttpContext context, string gatewayName, IReadOnlyDictionary<string, string> data)
    {
        var services = context.RequestServices;
        var gateway = services.GetServices<IPaymentGateway>().FirstOrDefault(g => g.Name == gatewayName)
            ?? throw new InvalidOperationException($"No IPaymentGateway named '{gatewayName}' is registered.");
        var handler = services.GetRequiredService<IPaymentNotificationHandler>();
        var logger = Logger(context);
        var ct = context.RequestAborted;

        var notification = gateway.VerifyCallback(data);
        if (!notification.IsValid)
        {
            logger.LogWarning("Rejected {Gateway} notification: {Error}", gatewayName, notification.Error);
            return Outcome.Invalid;
        }

        var order = await handler.FindOrderAsync(gatewayName, notification.OrderId, ct).ConfigureAwait(false);
        if (order is null)
        {
            logger.LogWarning("{Gateway} notification for unknown order {OrderId}", gatewayName, notification.OrderId);
            return Outcome.OrderNotFound;
        }

        if (order.Amount != notification.Amount)
        {
            logger.LogWarning(
                "{Gateway} notification for order {OrderId} has amount {Amount}, expected {Expected}",
                gatewayName, notification.OrderId, notification.Amount, order.Amount);
            return Outcome.AmountMismatch;
        }

        // Pending or unknown results are not final: leave the order open so the final notification still applies.
        var isFinal = notification.Status is PaymentStatus.Success or PaymentStatus.Failed or PaymentStatus.Cancelled or PaymentStatus.Refunded;
        if (isFinal && !order.IsCompleted)
        {
            await handler.HandleAsync(gatewayName, notification, ct).ConfigureAwait(false);
        }

        // Unknown can mean the customer was charged: warn, because the gateway stops retrying and the handler is not called.
        logger.Log(
            notification.Status == PaymentStatus.Unknown ? LogLevel.Warning : LogLevel.Information,
            "{Gateway} notification for order {OrderId}: {Status} ({ProviderCode}), already completed: {AlreadyCompleted}",
            gatewayName, notification.OrderId, notification.Status, notification.ProviderCode, order.IsCompleted);
        return order.IsCompleted ? Outcome.AlreadyCompleted : Outcome.Handled;
    }
}
