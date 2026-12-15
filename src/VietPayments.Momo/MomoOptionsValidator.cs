using Microsoft.Extensions.Options;

namespace VietPayments.Momo;

internal sealed class MomoOptionsValidator : IValidateOptions<MomoOptions>
{
    public ValidateOptionsResult Validate(string? name, MomoOptions options)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(options.PartnerCode))
        {
            errors.Add("MoMo PartnerCode is required.");
        }

        if (string.IsNullOrWhiteSpace(options.AccessKey))
        {
            errors.Add("MoMo AccessKey is required.");
        }

        if (string.IsNullOrWhiteSpace(options.SecretKey))
        {
            errors.Add("MoMo SecretKey is required.");
        }

        if (options.Lang is not ("vi" or "en"))
        {
            errors.Add("MoMo Lang must be \"vi\" or \"en\".");
        }

        if (!IsHttpUrl(options.RedirectUrl))
        {
            errors.Add("MoMo RedirectUrl must be an absolute http(s) URL.");
        }

        if (!IsHttpUrl(options.IpnUrl))
        {
            errors.Add("MoMo IpnUrl must be an absolute http(s) URL.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    // Unset is allowed: the URL can come from each request instead.
    private static bool IsHttpUrl(Uri? url) =>
        url is null || (url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp));
}
