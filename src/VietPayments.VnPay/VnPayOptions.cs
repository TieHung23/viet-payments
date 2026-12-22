namespace VietPayments.VnPay;

/// <summary>
/// Credentials and defaults for the VNPay gateway.
/// Keep <see cref="HashSecret"/> in user secrets or environment variables.
/// </summary>
public sealed class VnPayOptions
{
    /// <summary>Which VNPay endpoint to use. Defaults to <see cref="PaymentEnvironment.Sandbox"/>.</summary>
    public PaymentEnvironment Environment { get; set; } = PaymentEnvironment.Sandbox;

    /// <summary>The merchant's website code (<c>vnp_TmnCode</c>).</summary>
    public string TmnCode { get; set; } = "";

    /// <summary>The secret used to sign requests and verify callbacks (<c>vnp_HashSecret</c>).</summary>
    public string HashSecret { get; set; } = "";

    /// <summary>Default URL the customer returns to after paying. Can be overridden per request.</summary>
    public Uri? ReturnUrl { get; set; }

    /// <summary>Language of the payment page: <c>"vn"</c> (default) or <c>"en"</c>.</summary>
    public string Locale { get; set; } = "vn";

    /// <summary>VNPay's goods category code (<c>vnp_OrderType</c>). Defaults to <c>"other"</c>.</summary>
    public string OrderType { get; set; } = "other";

    /// <summary>How long the customer has to pay. Defaults to 15 minutes.</summary>
    public TimeSpan ExpireAfter { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The IP address of this server, sent with queries and refunds.</summary>
    public string ServerIpAddress { get; set; } = "127.0.0.1";
}
