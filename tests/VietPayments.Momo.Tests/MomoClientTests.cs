using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using VietPayments.Momo.Models;
using VietPayments.Momo.Signing;

namespace VietPayments.Momo.Tests;

public class MomoClientTests
{
    private static MomoOptions Options(PaymentEnvironment env = PaymentEnvironment.Sandbox) => new()
    {
        Environment = env,
        PartnerCode = "MOMO_TEST",
        AccessKey = "test-access-key",
        SecretKey = "test-secret-key-not-real",
        RedirectUrl = new Uri("https://shop.example/return"),
        IpnUrl = new Uri("https://shop.example/ipn"),
    };

    private static MomoClient Client(FakeHttpHandler handler, MomoOptions? options = null) =>
        new(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(options ?? Options()));

    private static readonly CreatePaymentRequest Order = new()
    {
        OrderId = "DH-001",
        Amount = 50000,
        Description = "Thanh toán đơn hàng DH-001",
    };

    [Fact]
    public async Task CreatePayment_posts_a_signed_request_and_returns_the_pay_url()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"partnerCode":"MOMO_TEST","orderId":"DH-001","requestId":"r","amount":50000,"responseTime":1,
             "message":"Successful.","resultCode":0,"payUrl":"https://test-payment.momo.vn/pay","deeplink":"momo://x","qrCodeUrl":"0002"}
            """);

        var result = await Client(handler).CreatePaymentAsync(Order, TestContext.Current.CancellationToken);

        handler.Request!.RequestUri.ShouldBe(new Uri("https://test-payment.momo.vn/v2/gateway/api/create"));
        var sent = JsonSerializer.Deserialize(handler.RequestBody!, MomoJsonContext.Default.MomoCreatePaymentRequest)!;
        sent.PartnerCode.ShouldBe("MOMO_TEST");
        sent.Amount.ShouldBe(50000);
        sent.OrderInfo.ShouldBe("Thanh toán đơn hàng DH-001");
        sent.RedirectUrl.ShouldBe("https://shop.example/return");
        sent.IpnUrl.ShouldBe("https://shop.example/ipn");
        sent.RequestType.ShouldBe("captureWallet");
        sent.Lang.ShouldBe("vi");
        sent.Signature.ShouldBe(MomoSignature.Sign("test-secret-key-not-real", MomoSignature.CreateRaw("test-access-key", sent)));
        handler.RequestBody!.ShouldNotContain("test-access-key");

        result.IsSuccess.ShouldBeTrue();
        result.PayUrl.ShouldBe("https://test-payment.momo.vn/pay");
        result.DeepLink.ShouldBe("momo://x");
        result.QrCodeUrl.ShouldBe("0002");
        result.ProviderCode.ShouldBe("0");
    }

    [Fact]
    public async Task CreatePayment_uses_request_urls_and_production_endpoint()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """{"resultCode":0,"payUrl":"https://payment.momo.vn/pay"}""");
        var order = Order with { ReturnUrl = new Uri("https://other.example/back"), NotifyUrl = new Uri("https://other.example/ipn") };

        await Client(handler, Options(PaymentEnvironment.Production)).CreatePaymentAsync(order, TestContext.Current.CancellationToken);

        handler.Request!.RequestUri.ShouldBe(new Uri("https://payment.momo.vn/v2/gateway/api/create"));
        handler.RequestBody!.ShouldContain("\"redirectUrl\":\"https://other.example/back\"");
        handler.RequestBody!.ShouldContain("\"ipnUrl\":\"https://other.example/ipn\"");
    }

    [Fact]
    public async Task CreatePayment_returns_a_rejection_instead_of_throwing()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.BadRequest, """{"resultCode":41,"message":"Duplicated orderId."}""");

        var result = await Client(handler).CreatePaymentAsync(Order, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.PayUrl.ShouldBeNull();
        result.ProviderCode.ShouldBe("41");
        result.ProviderMessage.ShouldBe("Duplicated orderId.");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, """{"resultCode":99}""")]
    [InlineData(HttpStatusCode.OK, "<html>oops</html>")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task CreatePayment_throws_on_unreadable_or_server_error_responses(HttpStatusCode status, string body)
    {
        var ex = await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(FakeHttpHandler.Json(status, body)).CreatePaymentAsync(Order, TestContext.Current.CancellationToken));

        ex.Gateway.ShouldBe("momo");
    }

    [Fact]
    public async Task CreatePayment_wraps_network_failures()
    {
        var handler = new FakeHttpHandler(() => throw new HttpRequestException("connection refused"));

        var ex = await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(handler).CreatePaymentAsync(Order, TestContext.Current.CancellationToken));

        ex.InnerException.ShouldBeOfType<HttpRequestException>();
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => throw new IOException("connection reset");

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => throw new IOException("connection reset");
    }

    [Fact]
    public async Task CreatePayment_wraps_failures_while_reading_the_response()
    {
        var handler = new FakeHttpHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) });

        var ex = await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(handler).CreatePaymentAsync(Order, TestContext.Current.CancellationToken));

        ex.Gateway.ShouldBe("momo");
    }

    [Fact]
    public async Task CreatePayment_throws_when_no_url_is_configured()
    {
        var options = Options();
        options.IpnUrl = null;

        await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(FakeHttpHandler.Json(HttpStatusCode.OK, "{}"), options).CreatePaymentAsync(Order, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Query_maps_status_and_detects_full_refund()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"orderId":"DH-001","amount":50000,"transId":4088878653,"resultCode":0,"message":"Successful.",
             "refundTrans":[{"orderId":"RF-1","amount":20000,"resultCode":0,"transId":1},
                            {"orderId":"RF-2","amount":30000,"resultCode":0,"transId":2}]}
            """);

        var result = await Client(handler).QueryAsync(new QueryPaymentRequest { OrderId = "DH-001" }, TestContext.Current.CancellationToken);

        handler.Request!.RequestUri.ShouldBe(new Uri("https://test-payment.momo.vn/v2/gateway/api/query"));
        var sent = JsonSerializer.Deserialize(handler.RequestBody!, MomoJsonContext.Default.MomoQueryRequest)!;
        sent.Signature.ShouldBe(MomoSignature.Sign("test-secret-key-not-real", MomoSignature.QueryRaw("test-access-key", sent)));
        result.Status.ShouldBe(PaymentStatus.Refunded);
        result.Amount.ShouldBe(50000);
        result.TransactionId.ShouldBe("4088878653");
    }

    [Fact]
    public async Task Query_keeps_success_for_a_partial_refund()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"amount":50000,"transId":1,"resultCode":0,"refundTrans":[{"amount":20000,"resultCode":0}]}
            """);

        (await Client(handler).QueryAsync(new QueryPaymentRequest { OrderId = "DH-001" }, TestContext.Current.CancellationToken)).Status.ShouldBe(PaymentStatus.Success);
    }

    [Fact]
    public async Task Refund_sends_the_refund_id_as_order_id_and_the_numeric_trans_id()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"orderId":"RF-1","amount":20000,"transId":2820086739,"resultCode":0,"message":"Successful."}
            """);
        var refund = new RefundRequest { OrderId = "DH-001", TransactionId = "4088878653", RefundId = "RF-1", Amount = 20000 };

        var result = await Client(handler).RefundAsync(refund, TestContext.Current.CancellationToken);

        handler.Request!.RequestUri.ShouldBe(new Uri("https://test-payment.momo.vn/v2/gateway/api/refund"));
        var sent = JsonSerializer.Deserialize(handler.RequestBody!, MomoJsonContext.Default.MomoRefundRequest)!;
        sent.OrderId.ShouldBe("RF-1");
        sent.RequestId.ShouldBe("RF-1");
        sent.TransId.ShouldBe(4088878653);
        sent.Description.ShouldBe("");
        sent.Signature.ShouldBe(MomoSignature.Sign("test-secret-key-not-real", MomoSignature.RefundRaw("test-access-key", sent)));
        result.Status.ShouldBe(PaymentStatus.Success);
        result.TransactionId.ShouldBe("2820086739");
    }

    [Theory]
    [InlineData("abc", "RF-1")]
    [InlineData("4088878653", "")]
    [InlineData("4088878653", "RF-4567890123456789012345678901234567890123456789012")]
    public async Task Refund_rejects_ids_momo_would_refuse(string transactionId, string refundId)
    {
        var refund = new RefundRequest { OrderId = "DH-001", TransactionId = transactionId, RefundId = refundId, Amount = 1000 };

        await Should.ThrowAsync<ArgumentException>(
            () => Client(FakeHttpHandler.Json(HttpStatusCode.OK, "{}")).RefundAsync(refund, TestContext.Current.CancellationToken));
    }
}
