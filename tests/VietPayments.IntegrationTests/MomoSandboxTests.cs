using Microsoft.Extensions.DependencyInjection;
using VietPayments.Momo;

namespace VietPayments.IntegrationTests;

// Calls the real MoMo sandbox. Skipped unless the three variables below are set.
[Trait("Category", "Integration")]
public class MomoSandboxTests
{
    private static readonly string? PartnerCode = Environment.GetEnvironmentVariable("VIETPAYMENTS_MOMO_PARTNER_CODE");
    private static readonly string? AccessKey = Environment.GetEnvironmentVariable("VIETPAYMENTS_MOMO_ACCESS_KEY");
    private static readonly string? SecretKey = Environment.GetEnvironmentVariable("VIETPAYMENTS_MOMO_SECRET_KEY");

    [Fact]
    public async Task Creates_a_payment_link_that_is_pending_until_paid()
    {
        Assert.SkipWhen(
            string.IsNullOrEmpty(PartnerCode) || string.IsNullOrEmpty(AccessKey) || string.IsNullOrEmpty(SecretKey),
            "Set VIETPAYMENTS_MOMO_PARTNER_CODE, VIETPAYMENTS_MOMO_ACCESS_KEY and VIETPAYMENTS_MOMO_SECRET_KEY to run.");

        var services = new ServiceCollection();
        services.AddMomo(o =>
        {
            o.PartnerCode = PartnerCode!;
            o.AccessKey = AccessKey!;
            o.SecretKey = SecretKey!;
            o.RedirectUrl = new Uri("https://example.com/return");
            o.IpnUrl = new Uri("https://example.com/ipn");
        });
        using var provider = services.BuildServiceProvider();
        var momo = provider.GetRequiredService<IMomoClient>();
        var orderId = $"IT{Guid.NewGuid():N}";
        var ct = TestContext.Current.CancellationToken;

        var created = await momo.CreatePaymentAsync(
            new CreatePaymentRequest { OrderId = orderId, Amount = 10000, Description = "Kiểm thử tích hợp VietPayments" }, ct);

        created.IsSuccess.ShouldBeTrue($"{created.ProviderCode} {created.ProviderMessage}");
        created.PayUrl.ShouldStartWith("https://test-payment.momo.vn/");

        var status = await momo.QueryAsync(new QueryPaymentRequest { OrderId = orderId }, ct);
        status.Status.ShouldBe(PaymentStatus.Pending, $"{status.ProviderCode} {status.ProviderMessage}");
    }
}
