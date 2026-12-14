using VietPayments.Momo.Models;
using VietPayments.Momo.Signing;

namespace VietPayments.Momo.Tests.Signing;

// Inputs come from the examples in MoMo's docs (see docs/gateways/momo.md). The docs do not publish
// the keys behind their example signatures, so expected signatures use fake keys and were computed with:
//   printf '%s' "$RAW" | openssl dgst -sha256 -hmac "test-secret-key-not-real"
public class MomoSignatureTests
{
    private const string AccessKey = "test-access-key";
    private const string SecretKey = "test-secret-key-not-real";

    private static readonly MomoCreatePaymentRequest DocsCreate = new()
    {
        PartnerCode = "MOMOT5BZ20231213_TEST",
        RequestId = "Request_ID_1721725424433",
        Amount = 1000,
        OrderId = "Partner_Transaction_ID_1721725424433",
        OrderInfo = "Thank you for your purchase at MoMo_test",
        RedirectUrl = "https://momo.vn/",
        IpnUrl = "https://example.com/momo_ip",
        RequestType = "captureWallet",
        ExtraData = "eyJza3VzIjoiIn0=",
        Lang = "en",
    };

    private static Dictionary<string, string> DocsIpn() => new()
    {
        ["orderType"] = "momo_wallet",
        ["amount"] = "1000",
        ["partnerCode"] = "MOMOT5BZ20231213_TEST",
        ["orderId"] = "Partner_Transaction_ID_1721720620078",
        ["extraData"] = "eyJza3VzIjoiIn0=",
        ["transId"] = "4088878653",
        ["responseTime"] = "1721720663942",
        ["resultCode"] = "0",
        ["message"] = "Successful.",
        ["payType"] = "qr",
        ["requestId"] = "Request_ID_1721720620078",
        ["orderInfo"] = "Thank you for your purchase at MoMo_test",
    };

    private const string DocsIpnRaw =
        "accessKey=test-access-key&amount=1000&extraData=eyJza3VzIjoiIn0=&message=Successful."
        + "&orderId=Partner_Transaction_ID_1721720620078&orderInfo=Thank you for your purchase at MoMo_test"
        + "&orderType=momo_wallet&partnerCode=MOMOT5BZ20231213_TEST&payType=qr&requestId=Request_ID_1721720620078"
        + "&responseTime=1721720663942&resultCode=0&transId=4088878653";

    [Fact]
    public void Create_matches_docs_example()
    {
        var raw = MomoSignature.CreateRaw(AccessKey, DocsCreate);

        raw.ShouldBe(
            "accessKey=test-access-key&amount=1000&extraData=eyJza3VzIjoiIn0=&ipnUrl=https://example.com/momo_ip"
            + "&orderId=Partner_Transaction_ID_1721725424433&orderInfo=Thank you for your purchase at MoMo_test"
            + "&partnerCode=MOMOT5BZ20231213_TEST&redirectUrl=https://momo.vn/&requestId=Request_ID_1721725424433"
            + "&requestType=captureWallet");
        MomoSignature.Sign(SecretKey, raw).ShouldBe("5566418ba8aa4a930e0d761abe95be4c1fdd4ec178295dd4ab7605a806f0879c");
    }

    [Fact]
    public void Create_keeps_vietnamese_text_and_empty_extra_data_unencoded()
    {
        var request = DocsCreate with
        {
            OrderId = "DH-001",
            RequestId = "REQ-001",
            OrderInfo = "Thanh toán đơn hàng DH-001",
            ExtraData = "",
        };

        var raw = MomoSignature.CreateRaw(AccessKey, request);

        raw.ShouldBe(
            "accessKey=test-access-key&amount=1000&extraData=&ipnUrl=https://example.com/momo_ip&orderId=DH-001"
            + "&orderInfo=Thanh toán đơn hàng DH-001&partnerCode=MOMOT5BZ20231213_TEST&redirectUrl=https://momo.vn/"
            + "&requestId=REQ-001&requestType=captureWallet");
        MomoSignature.Sign(SecretKey, raw).ShouldBe("49393a4589d943a0c7090d7b5ff60e6b3628ce4e8cc6692b444f63a544605226");
    }

    [Fact]
    public void Create_signature_changes_when_amount_is_tampered() =>
        MomoSignature.Sign(SecretKey, MomoSignature.CreateRaw(AccessKey, DocsCreate with { Amount = 1001 }))
            .ShouldNotBe("5566418ba8aa4a930e0d761abe95be4c1fdd4ec178295dd4ab7605a806f0879c");

    [Fact]
    public void Query_matches_docs_example()
    {
        var request = new MomoQueryRequest
        {
            PartnerCode = "123456",
            RequestId = "1527246504579",
            OrderId = "1527246478428",
            Lang = "en",
        };

        var raw = MomoSignature.QueryRaw(AccessKey, request);

        raw.ShouldBe("accessKey=test-access-key&orderId=1527246478428&partnerCode=123456&requestId=1527246504579");
        MomoSignature.Sign(SecretKey, raw).ShouldBe("265acb5e6236761c1ca31a8000382bf7cb03c184476bf06491e2dc067272ef36");
    }

    [Fact]
    public void Refund_matches_docs_example_with_empty_description()
    {
        var request = new MomoRefundRequest
        {
            PartnerCode = "MOMO",
            OrderId = "1527297954700",
            RequestId = "1527314064527",
            Amount = 350000,
            TransId = 144492817,
            Lang = "en",
            Description = "",
        };

        var raw = MomoSignature.RefundRaw(AccessKey, request);

        raw.ShouldBe(
            "accessKey=test-access-key&amount=350000&description=&orderId=1527297954700&partnerCode=MOMO"
            + "&requestId=1527314064527&transId=144492817");
        MomoSignature.Sign(SecretKey, raw).ShouldBe("c182864957adbd82082495379d42a2cd230e0f39674ad1af764af68a45f6e1f0");
    }

    [Fact]
    public void Ipn_matches_docs_example_regardless_of_field_order()
    {
        var raw = MomoSignature.IpnRaw(AccessKey, DocsIpn());

        raw.ShouldBe(DocsIpnRaw);
        MomoSignature.Sign(SecretKey, raw!).ShouldBe("e9239a0ee9edaf4f65a27d1149a3e5034b3883155c3447224ee07bf4e15a0dc8");
    }

    [Fact]
    public void Ipn_ignores_fields_outside_the_signature()
    {
        var data = DocsIpn();
        data["partnerUserId"] = "attacker-controlled";
        data["userFee"] = "0";

        MomoSignature.IpnRaw(AccessKey, data).ShouldBe(DocsIpnRaw);
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("extraData")]
    [InlineData("transId")]
    [InlineData("resultCode")]
    public void Ipn_returns_null_when_a_signed_field_is_missing(string field)
    {
        var data = DocsIpn();
        data.Remove(field);

        MomoSignature.IpnRaw(AccessKey, data).ShouldBeNull();
    }

    [Fact]
    public void Ipn_signature_changes_when_amount_is_tampered()
    {
        var data = DocsIpn();
        data["amount"] = "100000";

        MomoSignature.Sign(SecretKey, MomoSignature.IpnRaw(AccessKey, data)!)
            .ShouldNotBe("e9239a0ee9edaf4f65a27d1149a3e5034b3883155c3447224ee07bf4e15a0dc8");
    }
}
