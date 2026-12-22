using Microsoft.Extensions.DependencyInjection;
using VietPayments.VnPay;

namespace VietPayments.IntegrationTests;

// Opens the real VNPay sandbox. Skipped unless the two variables below are set.
[Trait("Category", "Integration")]
public class VnPaySandboxTests
{
    private static readonly string? TmnCode = Environment.GetEnvironmentVariable("VIETPAYMENTS_VNPAY_TMN_CODE");
    private static readonly string? HashSecret = Environment.GetEnvironmentVariable("VIETPAYMENTS_VNPAY_HASH_SECRET");

    [Fact]
    public async Task Payment_url_opens_the_payment_method_page()
    {
        Assert.SkipWhen(
            string.IsNullOrEmpty(TmnCode) || string.IsNullOrEmpty(HashSecret),
            "Set VIETPAYMENTS_VNPAY_TMN_CODE and VIETPAYMENTS_VNPAY_HASH_SECRET to run.");

        var services = new ServiceCollection();
        services.AddVnPay(o => (o.TmnCode, o.HashSecret, o.ReturnUrl) = (TmnCode!, HashSecret!, new Uri("https://example.com/return")));
        using var provider = services.BuildServiceProvider();
        var ct = TestContext.Current.CancellationToken;

        var created = await provider.GetRequiredService<IVnPayClient>().CreatePaymentAsync(
            new CreatePaymentRequest
            {
                OrderId = $"IT{Guid.NewGuid():N}",
                Amount = 10000,
                Description = "Kiểm thử tích hợp VietPayments",
                ClientIpAddress = "127.0.0.1",
            },
            ct);

        // Plays the customer's browser: VNPay needs cookies, and shows Error.html for a wrong signature or merchant.
        using var browser = new HttpClient();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
        using var page = await browser.GetAsync(new Uri(created.PayUrl!), ct);

        page.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/paymentv2/Transaction/PaymentMethod.html");
    }
}
