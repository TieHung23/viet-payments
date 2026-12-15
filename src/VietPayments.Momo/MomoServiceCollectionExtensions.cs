using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VietPayments;
using VietPayments.Momo;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the MoMo gateway.
/// </summary>
public static class MomoServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IMomoClient"/> as a typed HTTP client, also resolvable as <see cref="IPaymentGateway"/>.
    /// Options are validated when the host starts.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the MoMo credentials and defaults.</param>
    /// <returns>The builder for the MoMo HTTP client, to add handlers or resilience.</returns>
    public static IHttpClientBuilder AddMomo(this IServiceCollection services, Action<MomoOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<MomoOptions>().Configure(configure).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MomoOptions>, MomoOptionsValidator>());
        services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<IMomoClient>());
        return services.AddHttpClient<IMomoClient, MomoClient>();
    }
}
