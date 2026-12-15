using VietPayments.Momo.Signing;

namespace VietPayments.Momo.Tests;

// The IPN example from MoMo's docs, signed with fake keys (see Signing/MomoSignatureTests).
public class MomoVerifyCallbackTests
{
    private const string AccessKey = "test-access-key";
    private const string SecretKey = "test-secret-key-not-real";
    private const string DocsSignature = "e9239a0ee9edaf4f65a27d1149a3e5034b3883155c3447224ee07bf4e15a0dc8";

    private static readonly MomoClient Client = new(
        new HttpClient(),
        Microsoft.Extensions.Options.Options.Create(new MomoOptions
        {
            PartnerCode = "MOMOT5BZ20231213_TEST",
            AccessKey = AccessKey,
            SecretKey = SecretKey,
        }));

    private static Dictionary<string, string> Ipn(string signature = DocsSignature) => new()
    {
        ["partnerCode"] = "MOMOT5BZ20231213_TEST",
        ["orderId"] = "Partner_Transaction_ID_1721720620078",
        ["requestId"] = "Request_ID_1721720620078",
        ["amount"] = "1000",
        ["orderInfo"] = "Thank you for your purchase at MoMo_test",
        ["orderType"] = "momo_wallet",
        ["transId"] = "4088878653",
        ["resultCode"] = "0",
        ["message"] = "Successful.",
        ["payType"] = "qr",
        ["responseTime"] = "1721720663942",
        ["extraData"] = "eyJza3VzIjoiIn0=",
        ["signature"] = signature,
        ["partnerUserId"] = "unsigned-and-ignored",
    };

    private static Dictionary<string, string> Resigned(Action<Dictionary<string, string>> change)
    {
        var data = Ipn();
        change(data);
        data["signature"] = MomoSignature.Sign(SecretKey, MomoSignature.IpnRaw(AccessKey, data)!);
        return data;
    }

    [Fact]
    public void Accepts_the_docs_example()
    {
        var result = Client.VerifyCallback(Ipn());

        result.IsValid.ShouldBeTrue();
        result.OrderId.ShouldBe("Partner_Transaction_ID_1721720620078");
        result.Amount.ShouldBe(1000);
        result.Status.ShouldBe(PaymentStatus.Success);
        result.TransactionId.ShouldBe("4088878653");
        result.ProviderCode.ShouldBe("0");
        result.ProviderMessage.ShouldBe("Successful.");
    }

    [Fact]
    public void Accepts_an_uppercase_signature() =>
        Client.VerifyCallback(Ipn(DocsSignature.ToUpperInvariant())).IsValid.ShouldBeTrue();

    [Fact]
    public void Rejects_a_tampered_amount()
    {
        var data = Ipn();
        data["amount"] = "1000000";

        var result = Client.VerifyCallback(data);

        result.IsValid.ShouldBeFalse();
        result.Error.ShouldBe("Invalid signature.");
        result.OrderId.ShouldBeNull();
    }

    [Fact]
    public void Rejects_a_wrong_signature() =>
        Client.VerifyCallback(Ipn(new string('0', 64))).Error.ShouldBe("Invalid signature.");

    [Fact]
    public void Rejects_a_missing_signature()
    {
        var data = Ipn();
        data.Remove("signature");

        Client.VerifyCallback(data).Error.ShouldBe("Missing signature.");
    }

    [Fact]
    public void Rejects_a_missing_signed_field()
    {
        var data = Ipn();
        data.Remove("transId");

        Client.VerifyCallback(data).Error.ShouldBe("Missing a signed field.");
    }

    [Fact]
    public void Rejects_a_signed_callback_for_another_partner() =>
        Client.VerifyCallback(Resigned(d => d["partnerCode"] = "OTHER_PARTNER")).Error.ShouldBe("Partner code does not match.");

    [Fact]
    public void Maps_a_declined_payment_to_cancelled()
    {
        var result = Client.VerifyCallback(Resigned(d =>
        {
            d["resultCode"] = "1006";
            d["message"] = "Giao dịch bị từ chối bởi người dùng.";
        }));

        result.IsValid.ShouldBeTrue();
        result.Status.ShouldBe(PaymentStatus.Cancelled);
        result.ProviderMessage.ShouldBe("Giao dịch bị từ chối bởi người dùng.");
    }
}
