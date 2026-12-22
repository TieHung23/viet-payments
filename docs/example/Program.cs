using Payments;
using VietPayments;

var builder = WebApplication.CreateBuilder(args);
builder.AddPayments();
builder.Services.AddSingleton<InMemoryOrderStore>();
builder.Services.AddSingleton<IOrderStore>(sp => sp.GetRequiredService<InMemoryOrderStore>());

var app = builder.Build();
app.MapPayments();

// A real shop computes the amount from its own products and prices. The tutorial accepts it to stay short.
app.MapPost("/orders", async (CreateOrder input, HttpContext http, InMemoryOrderStore orders, PaymentService payments, CancellationToken ct) =>
{
    if (input.Amount <= 0)
    {
        return Results.BadRequest("The amount must be positive.");
    }

    var order = orders.Create(input.Amount);
    try
    {
        var payment = await payments.CreateAsync(order.Id, input.Gateway, http.Connection.RemoteIpAddress?.ToString(), ct);
        return payment.IsSuccess
            ? Results.Ok(new { order.Id, payment.PayUrl })
            : Results.Problem($"{input.Gateway} rejected the payment: {payment.ProviderCode} {payment.ProviderMessage}");
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(ex.Message);
    }
    catch (PaymentGatewayException)
    {
        return Results.Problem("The payment gateway could not be reached. Try again later.", statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/orders/{id}", async (string id, InMemoryOrderStore orders, CancellationToken ct) =>
    await orders.FindAsync(id, ct) is { } order
        ? Results.Ok(new { order.Id, order.Amount, Status = order.Status.ToString(), order.TransactionId })
        : Results.NotFound());

app.Run();

internal sealed record CreateOrder(long Amount, string Gateway);
