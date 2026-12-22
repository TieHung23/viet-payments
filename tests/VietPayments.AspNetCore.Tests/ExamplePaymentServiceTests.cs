using Microsoft.Extensions.Logging.Abstractions;
using Payments;

namespace VietPayments.AspNetCore.Tests;

// docs/example is copied into applications by the tutorial and the agent skill, so its money rules are tested here.
public class ExamplePaymentServiceTests
{
    private sealed class FakeGateway(PaymentStatus status, long? amount) : IPaymentGateway
    {
        public string Name => "fake";

        public Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CreatePaymentResult { IsSuccess = true, OrderId = request.OrderId, PayUrl = "https://pay.example", RawResponse = "" });

        public Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default) =>
            Task.FromResult(new PaymentStatusResult { OrderId = request.OrderId, Status = status, Amount = amount, TransactionId = "T1", RawResponse = "" });

        public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default) => throw new NotSupportedException();

        public CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data) => CallbackVerificationResult.Invalid("forged");
    }

    private static async Task<(PaymentService Payments, string OrderId)> StartPayment(PaymentStatus status = PaymentStatus.Success, long? amount = 50000)
    {
        var orders = new InMemoryOrderStore();
        var payments = new PaymentService([new FakeGateway(status, amount)], orders, NullLogger<PaymentService>.Instance);
        var id = orders.Create(50000).Id;
        await payments.CreateAsync(id, "fake", null, TestContext.Current.CancellationToken);
        return (payments, id);
    }

    [Theory]
    [InlineData(PaymentStatus.Success, 50000L, PaymentStatus.Success)]
    [InlineData(PaymentStatus.Cancelled, null, PaymentStatus.Cancelled)]
    [InlineData(PaymentStatus.Success, 10000L, PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Success, null, PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Unknown, 50000L, PaymentStatus.Pending)]
    public async Task Refresh_completes_only_on_a_final_result_with_the_right_amount(PaymentStatus status, long? amount, PaymentStatus expected)
    {
        var (payments, id) = await StartPayment(status, amount);

        (await payments.RefreshAsync(id, TestContext.Current.CancellationToken))!.Status.ShouldBe(expected);
    }

    [Fact]
    public async Task An_order_gets_one_payment()
    {
        var (payments, id) = await StartPayment();

        await Should.ThrowAsync<InvalidOperationException>(() => payments.CreateAsync(id, "fake", null));
    }

    [Fact]
    public async Task A_forged_return_is_rejected()
    {
        var (payments, _) = await StartPayment();

        (await payments.HandleReturnAsync("fake", new Dictionary<string, string>(), TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task A_notification_from_another_gateway_does_not_match_the_order()
    {
        var (payments, id) = await StartPayment();
        IPaymentNotificationHandler handler = payments;

        (await handler.FindOrderAsync("fake", id, TestContext.Current.CancellationToken)).ShouldBe(new PaymentOrder(50000, false));
        (await handler.FindOrderAsync("other", id, TestContext.Current.CancellationToken)).ShouldBeNull();
    }
}
