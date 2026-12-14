using System.Text.Json;
using VietPayments.Momo.Models;

namespace VietPayments.Momo.Tests.Models;

public class MomoJsonTests
{
    [Fact]
    public void Create_request_uses_momo_field_names_and_omits_access_key()
    {
        var request = new MomoCreatePaymentRequest
        {
            PartnerCode = "MOMO",
            RequestId = "REQ-1",
            Amount = 1000,
            OrderId = "DH-1",
            OrderInfo = "Thanh toán",
            RedirectUrl = "https://shop.example/return",
            IpnUrl = "https://shop.example/ipn",
            RequestType = "captureWallet",
            ExtraData = "",
            Lang = "vi",
            Signature = "abc",
        };

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(request, MomoJsonContext.Default.MomoCreatePaymentRequest));

        json.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(
        [
            "partnerCode", "requestId", "amount", "orderId", "orderInfo", "redirectUrl",
            "ipnUrl", "requestType", "extraData", "lang", "signature",
        ]);
        json.RootElement.GetProperty("amount").ValueKind.ShouldBe(JsonValueKind.Number);
        json.RootElement.GetProperty("orderInfo").GetString().ShouldBe("Thanh toán");
    }

    [Fact]
    public void Create_response_reads_docs_example()
    {
        const string body = """
            {
                "partnerCode": "MOMOT5BZ20231213_TEST",
                "orderId": "Partner_Transaction_ID_1721720620078",
                "requestId": "Request_ID_1721720620078",
                "amount": 1000,
                "responseTime": 1721720619912,
                "message": "Successful.",
                "resultCode": 0,
                "payUrl": "https://test-payment.momo.vn/v2/gateway/pay?t=abc",
                "deeplink": "momo://app?action=payWithApp",
                "qrCodeUrl": "00020101021226110007vn.momo"
            }
            """;

        var response = JsonSerializer.Deserialize(body, MomoJsonContext.Default.MomoCreatePaymentResponse)!;

        response.ResultCode.ShouldBe(0);
        response.Amount.ShouldBe(1000);
        response.ResponseTime.ShouldBe(1721720619912);
        response.PayUrl.ShouldBe("https://test-payment.momo.vn/v2/gateway/pay?t=abc");
        response.Deeplink.ShouldBe("momo://app?action=payWithApp");
        response.QrCodeUrl.ShouldBe("00020101021226110007vn.momo");
    }

    [Fact]
    public void Refund_response_reads_docs_example()
    {
        const string body = """
            {
                "partnerCode": "MOMO",
                "orderId": "OD1672315832109",
                "requestId": "RE1672315832109",
                "amount": 350000,
                "transId": 2820086739,
                "resultCode": 0,
                "message": "Successful.",
                "responseTime": 1672315843986
            }
            """;

        var response = JsonSerializer.Deserialize(body, MomoJsonContext.Default.MomoRefundResponse)!;

        response.TransId.ShouldBe(2820086739);
        response.Amount.ShouldBe(350000);
        response.ResultCode.ShouldBe(0);
    }
}
