using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VietPayments;
using VietPayments.VnPay;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the VNPay gateway.
/// </summary>
public static class VnPayServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IVnPayClient"/> as a typed HTTP client, also resolvable as <see cref="IPaymentGateway"/>.
    /// Options are validated when the host starts.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the VNPay credentials and defaults.</param>
    /// <returns>The builder for the VNPay HTTP client, to add handlers or resilience.</returns>
    public static IHttpClientBuilder AddVnPay(this IServiceCollection services, Action<VnPayOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<VnPayOptions>().Configure(configure).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<VnPayOptions>, VnPayOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<IVnPayClient>());

        // VNPay answers 403 to requests without a User-Agent, which HttpClient does not send by default.
        return services.AddHttpClient<IVnPayClient, VnPayClient>(http => http.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-httpclient"));
    }
}
