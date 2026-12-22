using VietPayments;
using VietPayments.AspNetCore;
using VietPayments.Sample.Web;

var builder = WebApplication.CreateBuilder(args);

// Credentials come from user secrets or environment variables (VietPayments__Momo__SecretKey, ...), never appsettings.json.
// Only gateways that have credentials are registered, so the sample runs with either one or both.
var momo = builder.Configuration.GetSection("VietPayments:Momo");
if (!string.IsNullOrEmpty(momo["PartnerCode"]))
{
    builder.Services.AddMomo(o => momo.Bind(o));
}

var vnpay = builder.Configuration.GetSection("VietPayments:VnPay");
if (!string.IsNullOrEmpty(vnpay["TmnCode"]))
{
    builder.Services.AddVnPay(o => vnpay.Bind(o));
}

builder.Services.AddSingleton<OrderStore>();
builder.Services.AddSingleton<IPaymentNotificationHandler>(sp => sp.GetRequiredService<OrderStore>());

var app = builder.Build();

// 1. Create an order and send the customer to the gateway ("momo" or "vnpay").
app.MapPost("/orders", async (CreateOrder input, HttpContext http, OrderStore orders, IEnumerable<IPaymentGateway> gateways, CancellationToken ct) =>
{
    var gateway = gateways.FirstOrDefault(g => g.Name == (input.Gateway ?? "momo"));
    if (gateway is null)
    {
        return Results.BadRequest("This gateway is unknown or has no credentials.");
    }

    var order = orders.Create(input.Amount);
    var payment = await gateway.CreatePaymentAsync(
        new CreatePaymentRequest
        {
            OrderId = order.Id,
            Amount = order.Amount,
            Description = $"Thanh toán đơn hàng {order.Id}",
            ClientIpAddress = http.Connection.RemoteIpAddress?.ToString(),
        },
        ct);
    if (!payment.IsSuccess)
    {
        return Results.Problem($"{gateway.Name} rejected the order: {payment.ProviderCode} {payment.ProviderMessage}");
    }

    // VNPay needs this time again to query or refund.
    orders.SetPaymentCreatedAt(order.Id, payment.CreatedAt);
    return Results.Ok(new { order.Id, payment.PayUrl });
});

// 2. The customer comes back here. This redirect is NOT proof of payment, so ask the gateway's query API.
//    Its answer also completes the order when no IPN arrived: MoMo, for example, may send none for a cancelled payment.
//    A real application should also query old pending orders regularly, because some customers never come back.
app.MapGet("/payments/{name}/return", async (string name, HttpRequest request, IEnumerable<IPaymentGateway> gateways, OrderStore orders, CancellationToken ct) =>
{
    if (gateways.FirstOrDefault(g => g.Name == name) is not { } gateway)
    {
        return Results.NotFound();
    }

    var redirect = gateway.VerifyCallback(PaymentCallbackReader.ReadQuery(request));
    if (!redirect.IsValid)
    {
        return Results.BadRequest(redirect.Error);
    }

    if (orders.Get(redirect.OrderId) is not { } order)
    {
        return Results.NotFound();
    }

    try
    {
        var status = await gateway.QueryAsync(new QueryPaymentRequest { OrderId = order.Id, CreatedAt = order.PaymentCreatedAt }, ct);
        orders.ApplyQuery(status);
        return Results.Ok(new { GatewayStatus = status.Status.ToString(), status.ProviderCode, status.ProviderMessage, Order = orders.Get(order.Id) });
    }
    catch (PaymentGatewayException ex)
    {
        // The customer may already have paid: show what the IPN recorded instead of an error page.
        app.Logger.LogWarning(ex, "Could not query order {OrderId}", order.Id);
        return Results.Ok(new { GatewayStatus = nameof(PaymentStatus.Unknown), ProviderCode = ex.ProviderCode, ProviderMessage = (string?)null, Order = orders.Get(order.Id) });
    }
});

// 3. The gateway calls these server to server. The library verifies the signature, then OrderStore checks order id and amount.
app.MapPaymentNotification("/payments/momo/ipn", "momo");
app.MapPaymentNotification("/payments/vnpay/ipn", "vnpay");

app.MapGet("/orders/{id}", (string id, OrderStore orders) => orders.Get(id) is { } order ? Results.Ok(order) : Results.NotFound());

app.Run();

internal sealed record CreateOrder(long Amount, string? Gateway);
