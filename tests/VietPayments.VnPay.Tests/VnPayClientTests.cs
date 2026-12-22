using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using VietPayments.VnPay.Signing;

namespace VietPayments.VnPay.Tests;

public class VnPayClientTests
{
    private const string Key = "test-secret-key-not-real";

    // 18:30 UTC is already the next day in Vietnam.
    private static readonly DateTimeOffset UtcNow = new(2026, 1, 31, 18, 30, 5, 678, TimeSpan.Zero);

    private static readonly CreatePaymentRequest Order = new()
    {
        OrderId = "DH-001",
        Amount = 50000,
        Description = "Thanh toán đơn hàng DH-001",
        ClientIpAddress = "113.160.92.202",
    };

    private static readonly QueryPaymentRequest Lookup = new() { OrderId = "DH-001", CreatedAt = UtcNow };

    private static readonly RefundRequest Refund = new()
    {
        OrderId = "DH-001",
        TransactionId = "14226112",
        RefundId = "RF-1",
        Amount = 20000,
        PaymentAmount = 50000,
        PaymentCreatedAt = UtcNow,
    };

    private static VnPayClient Client(FakeHttpHandler? handler = null, PaymentEnvironment env = PaymentEnvironment.Sandbox) => new(
        new HttpClient(handler ?? new FakeHttpHandler(() => throw new InvalidOperationException("No network."))),
        Microsoft.Extensions.Options.Options.Create(new VnPayOptions
        {
            Environment = env,
            TmnCode = "TESTTMN1",
            HashSecret = Key,
            ReturnUrl = new Uri("https://shop.example/return"),
        }),
        new FakeTimeProvider(UtcNow));

    private static FakeHttpHandler Reply(string[] signedFields, params (string Key, string Value)[] fields)
    {
        var body = fields.ToDictionary(f => f.Key, f => f.Value);
        body["vnp_SecureHash"] = VnPaySignature.Sign(Key, VnPaySignature.ApiRaw(body, signedFields));
        return FakeHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(body));
    }

    private static Dictionary<string, string> Sent(FakeHttpHandler handler) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(handler.RequestBody!)!;

    [Fact]
    public async Task CreatePayment_builds_a_signed_url_in_vietnam_time()
    {
        var result = await Client().CreatePaymentAsync(Order, TestContext.Current.CancellationToken);

        const string Raw = "vnp_Amount=5000000&vnp_Command=pay&vnp_CreateDate=20260201013005&vnp_CurrCode=VND&vnp_ExpireDate=20260201014505"
            + "&vnp_IpAddr=113.160.92.202&vnp_Locale=vn&vnp_OrderInfo=Thanh+toan+don+hang+DH-001&vnp_OrderType=other"
            + "&vnp_ReturnUrl=https%3A%2F%2Fshop.example%2Freturn&vnp_TmnCode=TESTTMN1&vnp_TxnRef=DH-001&vnp_Version=2.1.0";
        result.IsSuccess.ShouldBeTrue();
        result.PayUrl.ShouldBe($"https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?{Raw}&vnp_SecureHash={VnPaySignature.Sign(Key, Raw)}");
        result.CreatedAt.ShouldBe(new DateTimeOffset(2026, 2, 1, 1, 30, 5, TimeSpan.FromHours(7)));
    }

    [Fact]
    public async Task CreatePayment_uses_the_request_return_url_and_production_host()
    {
        var result = await Client(env: PaymentEnvironment.Production).CreatePaymentAsync(
            Order with { ReturnUrl = new Uri("https://other.example/back?a=1&b=2") }, TestContext.Current.CancellationToken);

        result.PayUrl!.ShouldStartWith("https://pay.vnpay.vn/vpcpay.html?");
        result.PayUrl!.ShouldContain("vnp_ReturnUrl=https%3A%2F%2Fother.example%2Fback%3Fa%3D1%26b%3D2&");
    }

    public static TheoryData<CreatePaymentRequest> InvalidOrders =>
    [
        Order with { OrderId = "" },
        Order with { OrderId = new string('1', 101) },
        Order with { Amount = 0 },
        Order with { ClientIpAddress = null },
        Order with { Description = "🎉" },
    ];

    [Theory]
    [MemberData(nameof(InvalidOrders))]
    public async Task CreatePayment_rejects_what_vnpay_would_refuse(CreatePaymentRequest order) =>
        await Should.ThrowAsync<ArgumentException>(() => Client().CreatePaymentAsync(order, TestContext.Current.CancellationToken));

    [Fact]
    public async Task Query_sends_the_original_creation_time_and_reads_the_status()
    {
        var handler = Reply(
            VnPaySignature.QueryResponseFields,
            ("vnp_ResponseId", "x"), ("vnp_Command", "querydr"), ("vnp_ResponseCode", "00"), ("vnp_Message", "QueryDR Success"),
            ("vnp_TmnCode", "TESTTMN1"), ("vnp_TxnRef", "DH-001"), ("vnp_Amount", "5000000"), ("vnp_BankCode", "NCB"),
            ("vnp_TransactionNo", "14226112"), ("vnp_TransactionType", "01"), ("vnp_TransactionStatus", "00"), ("vnp_OrderInfo", "x"));

        var result = await Client(handler).QueryAsync(Lookup, TestContext.Current.CancellationToken);

        handler.Request!.RequestUri.ShouldBe(new Uri("https://sandbox.vnpayment.vn/merchant_webapi/api/transaction"));
        var sent = Sent(handler);
        sent["vnp_Command"].ShouldBe("querydr");
        sent["vnp_TransactionDate"].ShouldBe("20260201013005");
        sent["vnp_SecureHash"].ShouldBe(VnPaySignature.Sign(Key, VnPaySignature.ApiRaw(sent, VnPaySignature.QueryFields)));
        handler.RequestBody!.ShouldNotContain(Key);
        result.Status.ShouldBe(PaymentStatus.Success);
        result.Amount.ShouldBe(50000);
        result.TransactionId.ShouldBe("14226112");
    }

    [Fact]
    public async Task Query_returns_request_errors_as_unknown()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.OK, """{"vnp_ResponseCode":"99","vnp_Message":"Unexpected error"}""");

        var result = await Client(handler).QueryAsync(Lookup, TestContext.Current.CancellationToken);

        result.Status.ShouldBe(PaymentStatus.Unknown);
        result.ProviderCode.ShouldBe("99");
        result.ProviderMessage.ShouldBe("Unexpected error");
    }

    [Fact]
    public async Task Query_rejects_a_success_with_a_wrong_signature()
    {
        var handler = FakeHttpHandler.Json(
            HttpStatusCode.OK, """{"vnp_ResponseCode":"00","vnp_TransactionType":"01","vnp_TransactionStatus":"00","vnp_SecureHash":"00"}""");

        await Should.ThrowAsync<PaymentGatewayException>(() => Client(handler).QueryAsync(Lookup, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, """{"vnp_ResponseCode":"99"}""")]
    [InlineData(HttpStatusCode.OK, "<html>oops</html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task Query_throws_on_unreadable_or_server_error_responses(HttpStatusCode status, string body) =>
        (await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(FakeHttpHandler.Json(status, body)).QueryAsync(Lookup, TestContext.Current.CancellationToken))).Gateway.ShouldBe("vnpay");

    [Fact]
    public async Task Query_wraps_network_failures() =>
        (await Should.ThrowAsync<PaymentGatewayException>(
            () => Client(new FakeHttpHandler(() => throw new HttpRequestException("refused"))).QueryAsync(Lookup, TestContext.Current.CancellationToken)))
        .InnerException.ShouldBeOfType<HttpRequestException>();

    [Fact]
    public async Task Query_requires_the_creation_time() =>
        await Should.ThrowAsync<ArgumentException>(
            () => Client().QueryAsync(Lookup with { CreatedAt = null }, TestContext.Current.CancellationToken));

    [Theory]
    [InlineData(20000, "03", "2000000")]
    [InlineData(50000, "02", "5000000")]
    public async Task Refund_tells_partial_from_full(long amount, string type, string sentAmount)
    {
        var handler = Reply(
            VnPaySignature.RefundResponseFields,
            ("vnp_ResponseCode", "00"), ("vnp_TransactionStatus", "05"), ("vnp_TransactionNo", "14226113"), ("vnp_Amount", sentAmount));

        var result = await Client(handler).RefundAsync(Refund with { Amount = amount }, TestContext.Current.CancellationToken);

        var sent = Sent(handler);
        sent["vnp_TransactionType"].ShouldBe(type);
        sent["vnp_Amount"].ShouldBe(sentAmount);
        sent["vnp_RequestId"].ShouldBe("RF-1");
        sent["vnp_TransactionNo"].ShouldBe("14226112");
        sent["vnp_TransactionDate"].ShouldBe("20260201013005");
        sent["vnp_SecureHash"].ShouldBe(VnPaySignature.Sign(Key, VnPaySignature.ApiRaw(sent, VnPaySignature.RefundFields)));
        result.Status.ShouldBe(PaymentStatus.Pending);
        result.Amount.ShouldBe(amount);
        result.TransactionId.ShouldBe("14226113");
    }

    public static TheoryData<RefundRequest> InvalidRefunds =>
    [
        Refund with { PaymentCreatedAt = null },
        Refund with { PaymentAmount = null },
        Refund with { Amount = 50001 },
        Refund with { Amount = 0 },
        Refund with { RefundId = new string('1', 33) },
    ];

    [Theory]
    [MemberData(nameof(InvalidRefunds))]
    public async Task Refund_rejects_incomplete_requests(RefundRequest refund) =>
        await Should.ThrowAsync<ArgumentException>(() => Client().RefundAsync(refund, TestContext.Current.CancellationToken));
}
