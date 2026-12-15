namespace VietPayments.Momo;

/// <summary>
/// Credentials and defaults for the MoMo gateway, from the MoMo business portal.
/// Keep <see cref="AccessKey"/> and <see cref="SecretKey"/> in user secrets or environment variables.
/// </summary>
public sealed class MomoOptions
{
    /// <summary>Which MoMo endpoint to call. Defaults to <see cref="PaymentEnvironment.Sandbox"/>.</summary>
    public PaymentEnvironment Environment { get; set; } = PaymentEnvironment.Sandbox;

    /// <summary>The merchant's partner code.</summary>
    public string PartnerCode { get; set; } = "";

    /// <summary>The access key. Only used inside signatures, never sent.</summary>
    public string AccessKey { get; set; } = "";

    /// <summary>The secret key used to sign requests and verify callbacks.</summary>
    public string SecretKey { get; set; } = "";

    /// <summary>Default URL the customer returns to after paying. Can be overridden per request.</summary>
    public Uri? RedirectUrl { get; set; }

    /// <summary>Default URL MoMo sends the IPN to. Can be overridden per request.</summary>
    public Uri? IpnUrl { get; set; }

    /// <summary>Language of MoMo's messages: <c>"vi"</c> (default) or <c>"en"</c>.</summary>
    public string Lang { get; set; } = "vi";
}
