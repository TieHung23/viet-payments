using VietPayments.VnPay.Signing;

namespace VietPayments.VnPay.Tests;

public class VnPayVerifyCallbackTests
{
    private const string Key = "test-secret-key-not-real";

    private static VnPayClient Client() => new(
        new HttpClient(new FakeHttpHandler(() => throw new InvalidOperationException("No network."))),
        Microsoft.Extensions.Options.Options.Create(new VnPayOptions { TmnCode = "CTTVNP01", HashSecret = Key }),
        TimeProvider.System);

    // The docs' example IPN. Signature: printf '%s' "$QUERY_WITHOUT_HASH" | openssl dgst -sha512 -hmac "test-secret-key-not-real"
    private static Dictionary<string, string> Ipn() => new()
    {
        ["vnp_Amount"] = "1000000",
        ["vnp_BankCode"] = "NCB",
        ["vnp_BankTranNo"] = "VNP14226112",
        ["vnp_CardType"] = "ATM",
        ["vnp_OrderInfo"] = "Thanh toan don hang thoi gian: 2023-12-07 17:00:44",
        ["vnp_PayDate"] = "20231207170112",
        ["vnp_ResponseCode"] = "00",
        ["vnp_TmnCode"] = "CTTVNP01",
        ["vnp_TransactionNo"] = "14226112",
        ["vnp_TransactionStatus"] = "00",
        ["vnp_TxnRef"] = "166117",
        ["vnp_SecureHash"] = "6569c3f171278fcbce380a730df137804e73a38992e553d606b04e8516ce5bda988a8beef8d3742db5ae605af4183e9d474a34d3cade50e25c5b3271c090ccfd",
    };

    private static Dictionary<string, string> Signed(params (string Key, string Value)[] changes)
    {
        var data = Ipn();
        foreach (var (key, value) in changes)
        {
            data[key] = value;
        }

        data["vnp_SecureHash"] = VnPaySignature.Sign(Key, VnPaySignature.UrlRaw(data));
        return data;
    }

    [Fact]
    public void Accepts_the_docs_example_and_returns_the_real_amount()
    {
        var result = Client().VerifyCallback(Ipn());

        result.IsValid.ShouldBeTrue(result.Error);
        result.OrderId.ShouldBe("166117");
        result.Amount.ShouldBe(10000);
        result.Status.ShouldBe(PaymentStatus.Success);
        result.TransactionId.ShouldBe("14226112");
        result.ProviderCode.ShouldBe("00");
    }

    [Fact]
    public void Ignores_the_hash_type_and_fields_that_are_not_vnpays()
    {
        var data = Ipn();
        data["vnp_SecureHashType"] = "HmacSHA512";
        data["utm_source"] = "mail";
        data["vnp_SecureHash"] = data["vnp_SecureHash"].ToUpperInvariant();

        Client().VerifyCallback(data).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("vnp_Amount", "100")]
    [InlineData("vnp_TxnRef", "166118")]
    [InlineData("vnp_ResponseCode", "24")]
    [InlineData("vnp_SecureHash", "00")]
    [InlineData("vnp_SecureHash", "")]
    [InlineData("vnp_Extra", "injected")]
    public void Rejects_tampered_data_without_exposing_it(string key, string value)
    {
        var data = Ipn();
        data[key] = value;

        var result = Client().VerifyCallback(data);

        result.IsValid.ShouldBeFalse();
        result.OrderId.ShouldBeNull();
        result.Amount.ShouldBeNull();
    }

    [Fact]
    public void Rejects_a_removed_field()
    {
        var data = Ipn();
        data.Remove("vnp_BankCode");

        Client().VerifyCallback(data).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("vnp_TmnCode", "OTHER001")]
    [InlineData("vnp_TxnRef", "")]
    [InlineData("vnp_Amount", "abc")]
    [InlineData("vnp_Amount", "1000001")]
    public void Rejects_signed_data_that_cannot_be_ours(string key, string value) =>
        Client().VerifyCallback(Signed((key, value))).IsValid.ShouldBeFalse();

    [Fact]
    public void Verifies_vietnamese_text() =>
        Client().VerifyCallback(Signed(("vnp_OrderInfo", "Thanh toán đơn hàng"))).IsValid.ShouldBeTrue();

    [Fact]
    public void A_suspicious_payment_shows_its_transaction_status_as_the_code()
    {
        var result = Client().VerifyCallback(Signed(("vnp_TransactionStatus", "07")));

        result.Status.ShouldBe(PaymentStatus.Unknown);
        result.ProviderCode.ShouldBe("07");
    }

    [Fact]
    public void A_cancelled_payment_has_no_transaction_id()
    {
        var result = Client().VerifyCallback(Signed(("vnp_ResponseCode", "24"), ("vnp_TransactionStatus", "02"), ("vnp_TransactionNo", "0")));

        result.Status.ShouldBe(PaymentStatus.Cancelled);
        result.TransactionId.ShouldBeNull();
    }
}
