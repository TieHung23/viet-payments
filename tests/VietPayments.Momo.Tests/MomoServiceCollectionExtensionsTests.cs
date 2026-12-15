using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace VietPayments.Momo.Tests;

public class MomoServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_the_client_as_momo_and_as_a_gateway()
    {
        var services = new ServiceCollection();
        services.AddMomo(o =>
        {
            o.PartnerCode = "MOMO_TEST";
            o.AccessKey = "test-access-key";
            o.SecretKey = "test-secret-key-not-real";
        });
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IMomoClient>().ShouldBeOfType<MomoClient>();
        provider.GetServices<IPaymentGateway>().Select(g => g.Name).ShouldBe(["momo"]);
    }

    [Fact]
    public void Rejects_invalid_options()
    {
        var services = new ServiceCollection();
        services.AddMomo(o => o.PartnerCode = "MOMO_TEST");
        using var provider = services.BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IMomoClient>());
    }
}
