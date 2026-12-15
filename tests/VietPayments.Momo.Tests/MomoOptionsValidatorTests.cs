namespace VietPayments.Momo.Tests;

public class MomoOptionsValidatorTests
{
    private static MomoOptions Valid() => new()
    {
        PartnerCode = "MOMO_TEST",
        AccessKey = "test-access-key",
        SecretKey = "test-secret-key-not-real",
        RedirectUrl = new Uri("https://shop.example/return"),
        IpnUrl = new Uri("https://shop.example/ipn"),
    };

    [Fact]
    public void Accepts_complete_options() =>
        new MomoOptionsValidator().Validate(null, Valid()).Succeeded.ShouldBeTrue();

    [Fact]
    public void Accepts_missing_urls_because_requests_can_set_them()
    {
        var options = Valid();
        options.RedirectUrl = null;
        options.IpnUrl = null;

        new MomoOptionsValidator().Validate(null, options).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Rejects_missing_keys_and_relative_url()
    {
        var options = Valid();
        options.SecretKey = "";
        options.AccessKey = " ";
        options.IpnUrl = new Uri("/ipn", UriKind.Relative);

        var result = new MomoOptionsValidator().Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.Failures!.ShouldBe(
        [
            "MoMo AccessKey is required.",
            "MoMo SecretKey is required.",
            "MoMo IpnUrl must be an absolute http(s) URL.",
        ]);
    }
}
