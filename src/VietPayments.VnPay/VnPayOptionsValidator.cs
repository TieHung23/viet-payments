using Microsoft.Extensions.Options;

namespace VietPayments.VnPay;

internal sealed class VnPayOptionsValidator : IValidateOptions<VnPayOptions>
{
    public ValidateOptionsResult Validate(string? name, VnPayOptions options)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(options.TmnCode))
        {
            errors.Add("VNPay TmnCode is required.");
        }

        if (string.IsNullOrWhiteSpace(options.HashSecret))
        {
            errors.Add("VNPay HashSecret is required.");
        }

        // Unset is allowed: the URL can come from each request instead.
        if (options.ReturnUrl is { } url && !(url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)))
        {
            errors.Add("VNPay ReturnUrl must be an absolute http(s) URL.");
        }

        if (options.Locale is not ("vn" or "en"))
        {
            errors.Add("VNPay Locale must be \"vn\" or \"en\".");
        }

        if (string.IsNullOrWhiteSpace(options.OrderType))
        {
            errors.Add("VNPay OrderType is required.");
        }

        if (options.ExpireAfter <= TimeSpan.Zero)
        {
            errors.Add("VNPay ExpireAfter must be positive.");
        }

        if (string.IsNullOrWhiteSpace(options.ServerIpAddress))
        {
            errors.Add("VNPay ServerIpAddress is required.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
