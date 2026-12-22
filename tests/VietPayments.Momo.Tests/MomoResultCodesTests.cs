namespace VietPayments.Momo.Tests;

public class MomoResultCodesTests
{
    [Theory]
    [InlineData(0, PaymentStatus.Success)]
    [InlineData(9000, PaymentStatus.Success)]
    [InlineData(1000, PaymentStatus.Pending)]
    [InlineData(7002, PaymentStatus.Pending)]
    [InlineData(1006, PaymentStatus.Cancelled)]
    [InlineData(1017, PaymentStatus.Cancelled)]
    [InlineData(1005, PaymentStatus.Failed)]
    [InlineData(99, PaymentStatus.Failed)]
    [InlineData(42, PaymentStatus.Unknown)]
    [InlineData(null, PaymentStatus.Unknown)]
    public void Maps_payment_codes(int? code, PaymentStatus expected) =>
        MomoResultCodes.ToPaymentStatus(code).ShouldBe(expected);

    [Theory]
    [InlineData(0, PaymentStatus.Success)]
    [InlineData(7002, PaymentStatus.Pending)]
    [InlineData(1081, PaymentStatus.Failed)]
    [InlineData(22, PaymentStatus.Failed)]
    [InlineData(40, PaymentStatus.Unknown)]
    [InlineData(41, PaymentStatus.Unknown)]
    [InlineData(43, PaymentStatus.Unknown)]
    [InlineData(99, PaymentStatus.Unknown)]
    [InlineData(null, PaymentStatus.Unknown)]
    public void Maps_refund_codes(int? code, PaymentStatus expected) =>
        MomoResultCodes.ToRefundStatus(code).ShouldBe(expected);
}
