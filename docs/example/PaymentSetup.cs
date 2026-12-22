using VietPayments.AspNetCore;

namespace Payments;

public static class PaymentSetup
{
    /// <summary>Registers every gateway that has credentials in configuration. Register your <see cref="IOrderStore"/> separately.</summary>
    public static void AddPayments(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration.GetSection("VietPayments");

        var momo = config.GetSection("Momo");
        if (!string.IsNullOrEmpty(momo["PartnerCode"]))
        {
            builder.Services.AddMomo(o =>
            {
                momo.Bind(o);
                o.RedirectUrl ??= PublicUrl(config, "payments/momo/return");
                o.IpnUrl ??= PublicUrl(config, "payments/momo/ipn");
            });
        }

        // VNPay's IPN URL is not sent with a payment: register {PublicUrl}/payments/vnpay/ipn with VNPay.
        var vnpay = config.GetSection("VnPay");
        if (!string.IsNullOrEmpty(vnpay["TmnCode"]))
        {
            builder.Services.AddVnPay(o =>
            {
                vnpay.Bind(o);
                o.ReturnUrl ??= PublicUrl(config, "payments/vnpay/return");
            });
        }

        builder.Services.AddScoped<PaymentService>();
        builder.Services.AddScoped<IPaymentNotificationHandler>(sp => sp.GetRequiredService<PaymentService>());
    }

    /// <summary>Maps the IPN endpoints (called by the gateways) and the return pages (opened by the customer).</summary>
    public static void MapPayments(this WebApplication app)
    {
        foreach (var gateway in new[] { "momo", "vnpay" })
        {
            // Gateways cannot sign in to your application. The signature protects these endpoints.
            app.MapPaymentNotification($"/payments/{gateway}/ipn", gateway).AllowAnonymous();

            app.MapGet($"/payments/{gateway}/return", async (HttpRequest request, PaymentService payments, CancellationToken ct) =>
                await payments.HandleReturnAsync(gateway, PaymentCallbackReader.ReadQuery(request), ct) is { } order
                    ? Results.Ok(new { order.Id, order.Amount, Status = order.Status.ToString() })
                    : Results.BadRequest("Unknown payment.")).AllowAnonymous();
        }
    }

    private static Uri PublicUrl(IConfiguration config, string path) =>
        new($"{(config["PublicUrl"] ?? throw new InvalidOperationException("Set VietPayments:PublicUrl to the address customers use.")).TrimEnd('/')}/{path}");
}
