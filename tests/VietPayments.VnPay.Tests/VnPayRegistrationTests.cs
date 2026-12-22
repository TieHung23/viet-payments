using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace VietPayments.VnPay.Tests;

public class VnPayRegistrationTests
{
    [Fact]
    public void Registers_the_client_as_vnpay_and_as_a_gateway()
    {
        var services = new ServiceCollection();
        services.AddVnPay(o => (o.TmnCode, o.HashSecret) = ("TESTTMN1", "test-secret-key-not-real"));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IVnPayClient>().ShouldBeOfType<VnPayClient>();
        provider.GetServices<IPaymentGateway>().Select(g => g.Name).ShouldBe(["vnpay"]);
    }

    [Fact]
    public void Rejects_invalid_options()
    {
        var services = new ServiceCollection();
        services.AddVnPay(o =>
        {
            o.TmnCode = "TESTTMN1";
            o.ReturnUrl = new Uri("/return", UriKind.Relative);
            o.Locale = "vi";
            o.ExpireAfter = TimeSpan.Zero;
        });
        using var provider = services.BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IVnPayClient>()).Failures.ShouldBe(
        [
            "VNPay HashSecret is required.",
            "VNPay ReturnUrl must be an absolute http(s) URL.",
            "VNPay Locale must be \"vn\" or \"en\".",
            "VNPay ExpireAfter must be positive.",
        ]);
    }
}
