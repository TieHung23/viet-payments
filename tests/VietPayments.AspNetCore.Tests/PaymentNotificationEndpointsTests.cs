using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VietPayments.AspNetCore.Tests;

public class PaymentNotificationEndpointsTests
{
    // Accepts a notification when "sig" is "ok"; stands in for a real gateway's signature check.
    private sealed class FakeGateway(string name) : IPaymentGateway
    {
        public string Name => name;

        public CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data) =>
            data.GetValueOrDefault("sig") == "ok"
                ? new CallbackVerificationResult
                {
                    IsValid = true,
                    OrderId = data["orderId"],
                    Amount = long.Parse(data["amount"]),
                    Status = Enum.Parse<PaymentStatus>(data.GetValueOrDefault("status") ?? "Success"),
                }
                : CallbackVerificationResult.Invalid("Invalid signature.");

        public Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeHandler(PaymentOrder? order) : IPaymentNotificationHandler
    {
        public List<CallbackVerificationResult> Handled { get; } = [];

        public Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
            Task.FromResult(orderId == "DH-1" ? order : null);

        public Task HandleAsync(string gateway, CallbackVerificationResult notification, CancellationToken ct)
        {
            Handled.Add(notification);
            return Task.CompletedTask;
        }
    }

    private sealed class LogLevels : List<LogLevel>, ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Add(logLevel);

        public void Dispose()
        {
        }
    }

    private static async Task<(int Status, FakeHandler Handler)> Send(
        string body, PaymentOrder? order, string gateway = "fake", LogLevels? logs = null)
    {
        var handler = new FakeHandler(order);
        var services = new ServiceCollection()
            .AddLogging(b => b.AddProvider(logs ?? []))
            .AddSingleton<IPaymentGateway>(new FakeGateway("fake"))
            .AddSingleton<IPaymentNotificationHandler>(handler)
            .BuildServiceProvider();
        var context = TestHttp.Post(body, services);

        await PaymentNotificationEndpoints.HandleAsync(context, gateway);

        return (context.Response.StatusCode, handler);
    }

    private const string Valid = """{"sig":"ok","orderId":"DH-1","amount":50000}""";

    [Fact]
    public async Task Handles_a_verified_notification_for_an_open_order()
    {
        var (status, handler) = await Send(Valid, new PaymentOrder(50000, IsCompleted: false));

        status.ShouldBe(StatusCodes.Status204NoContent);
        handler.Handled.Single().OrderId.ShouldBe("DH-1");
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Unknown")]
    public async Task Acknowledges_a_non_final_result_and_leaves_the_order_open(string status)
    {
        var (code, handler) = await Send(
            $$"""{"sig":"ok","orderId":"DH-1","amount":50000,"status":"{{status}}"}""", new PaymentOrder(50000, IsCompleted: false));

        code.ShouldBe(StatusCodes.Status204NoContent);
        handler.Handled.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Unknown", LogLevel.Warning)]
    [InlineData("Success", LogLevel.Information)]
    public async Task Warns_about_a_result_a_person_must_check(string status, LogLevel expected)
    {
        LogLevels logs = [];

        await Send($$"""{"sig":"ok","orderId":"DH-1","amount":50000,"status":"{{status}}"}""", new PaymentOrder(50000, false), logs: logs);

        logs.ShouldBe([expected]);
    }

    [Fact]
    public async Task Acknowledges_a_repeated_notification_without_updating_again()
    {
        var (status, handler) = await Send(Valid, new PaymentOrder(50000, IsCompleted: true));

        status.ShouldBe(StatusCodes.Status204NoContent);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Rejects_an_amount_that_differs_from_the_order()
    {
        var (status, handler) = await Send(Valid, new PaymentOrder(10000, IsCompleted: false));

        status.ShouldBe(StatusCodes.Status400BadRequest);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Rejects_an_unknown_order()
    {
        var (status, handler) = await Send("""{"sig":"ok","orderId":"DH-404","amount":50000}""", new PaymentOrder(50000, false));

        status.ShouldBe(StatusCodes.Status404NotFound);
        handler.Handled.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{"sig":"forged","orderId":"DH-1","amount":50000}""")]
    [InlineData("not json")]
    public async Task Rejects_unverified_or_unreadable_notifications(string body)
    {
        var (status, handler) = await Send(body, new PaymentOrder(50000, false));

        status.ShouldBe(StatusCodes.Status400BadRequest);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Fails_loudly_when_the_gateway_is_not_registered() =>
        await Should.ThrowAsync<InvalidOperationException>(() => Send(Valid, new PaymentOrder(50000, false), gateway: "momo"));

    private static async Task<(string Reply, FakeHandler Handler)> SendVnPay(string query, PaymentOrder? order, bool registered = true)
    {
        var handler = new FakeHandler(order);
        var services = new ServiceCollection().AddLogging().AddSingleton<IPaymentNotificationHandler>(handler);
        if (registered)
        {
            services.AddSingleton<IPaymentGateway>(new FakeGateway("vnpay"));
        }

        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        context.Request.QueryString = new QueryString(query);
        using var body = new MemoryStream();
        context.Response.Body = body;

        await PaymentNotificationEndpoints.HandleVnPayAsync(context);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        context.Response.ContentType.ShouldBe("application/json");
        return (System.Text.Encoding.UTF8.GetString(body.ToArray()), handler);
    }

    [Theory]
    [InlineData("?sig=ok&orderId=DH-1&amount=50000", false, "00", 1)]
    [InlineData("?sig=ok&orderId=DH-1&amount=50000", true, "02", 0)]
    [InlineData("?sig=ok&orderId=DH-404&amount=50000", false, "01", 0)]
    [InlineData("?sig=ok&orderId=DH-1&amount=10000", false, "04", 0)]
    [InlineData("?sig=forged&orderId=DH-1&amount=50000", false, "97", 0)]
    [InlineData("", false, "97", 0)]
    public async Task Answers_vnpay_with_its_reply_codes(string query, bool completed, string code, int handled)
    {
        var (reply, handler) = await SendVnPay(query, new PaymentOrder(50000, completed));

        System.Text.Json.JsonDocument.Parse(reply).RootElement.GetProperty("RspCode").GetString().ShouldBe(code);
        handler.Handled.Count.ShouldBe(handled);
    }

    [Fact]
    public async Task Asks_vnpay_to_retry_when_handling_fails() =>
        (await SendVnPay("?sig=ok&orderId=DH-1&amount=50000", new PaymentOrder(50000, false), registered: false)).Reply.ShouldContain("\"99\"");

    [Theory]
    [InlineData("vnpay", "GET")]
    [InlineData("momo", "POST")]
    public async Task Maps_the_method_each_gateway_uses(string gateway, string method)
    {
        await using var app = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder().Build();
        app.MapPaymentNotification("/ipn", gateway);

        ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).Single()
            .Metadata.GetMetadata<Microsoft.AspNetCore.Routing.IHttpMethodMetadata>()!.HttpMethods.ShouldBe([method]);
    }
}
