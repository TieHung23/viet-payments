using VietPayments;
using VietPayments.AspNetCore;
using VietPayments.Momo;
using VietPayments.Sample.Web;

var builder = WebApplication.CreateBuilder(args);

// Credentials come from user secrets or environment variables (VietPayments__Momo__SecretKey, ...), never appsettings.json.
builder.Services.AddMomo(o => builder.Configuration.GetSection("VietPayments:Momo").Bind(o));
builder.Services.AddSingleton<OrderStore>();
builder.Services.AddSingleton<IPaymentNotificationHandler>(sp => sp.GetRequiredService<OrderStore>());

var app = builder.Build();

// 1. Create an order and send the customer to MoMo.
app.MapPost("/orders", async (CreateOrder input, OrderStore orders, IMomoClient momo, CancellationToken ct) =>
{
    var order = orders.Create(input.Amount);
    var payment = await momo.CreatePaymentAsync(
        new CreatePaymentRequest { OrderId = order.Id, Amount = order.Amount, Description = $"Thanh toán đơn hàng {order.Id}" }, ct);

    return payment.IsSuccess
        ? Results.Ok(new { order.Id, payment.PayUrl })
        : Results.Problem($"MoMo rejected the order: {payment.ProviderCode} {payment.ProviderMessage}");
});

// 2. The customer comes back here. This redirect is NOT proof of payment: it only shows what MoMo's query API says.
//    The order itself is updated by the IPN below.
app.MapGet("/payments/momo/return", async (HttpRequest request, IMomoClient momo, OrderStore orders, CancellationToken ct) =>
{
    var redirect = momo.VerifyCallback(PaymentCallbackReader.ReadQuery(request));
    if (!redirect.IsValid)
    {
        return Results.BadRequest(redirect.Error);
    }

    var status = await momo.QueryAsync(new QueryPaymentRequest { OrderId = redirect.OrderId }, ct);
    return Results.Ok(new { redirect.OrderId, MomoStatus = status.Status.ToString(), Order = orders.Get(redirect.OrderId) });
});

// 3. MoMo calls this server to server. The library verifies the signature, then OrderStore checks order id and amount.
app.MapPaymentNotification("/payments/momo/ipn", "momo");

app.MapGet("/orders/{id}", (string id, OrderStore orders) => orders.Get(id) is { } order ? Results.Ok(order) : Results.NotFound());

app.Run();

internal sealed record CreateOrder(long Amount);
