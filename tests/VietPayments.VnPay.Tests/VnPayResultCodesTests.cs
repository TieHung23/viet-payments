namespace VietPayments.VnPay.Tests;

public class VnPayResultCodesTests
{
    [Theory]
    [InlineData("00", "00", PaymentStatus.Success)]
    [InlineData("00", "01", PaymentStatus.Pending)]
    [InlineData("00", "02", PaymentStatus.Failed)]
    [InlineData("00", "04", PaymentStatus.Unknown)]
    [InlineData("00", null, PaymentStatus.Unknown)]
    [InlineData("07", "00", PaymentStatus.Unknown)]
    [InlineData("24", "02", PaymentStatus.Cancelled)]
    [InlineData("51", "02", PaymentStatus.Failed)]
    [InlineData("11", "02", PaymentStatus.Failed)]
    [InlineData("88", "88", PaymentStatus.Unknown)]
    [InlineData(null, null, PaymentStatus.Unknown)]
    public void Maps_callbacks(string? response, string? transaction, PaymentStatus expected) =>
        VnPayResultCodes.ToPaymentStatus(response, transaction).ShouldBe(expected);

    [Theory]
    [InlineData("00", "01", "00", PaymentStatus.Success)]
    [InlineData("00", "01", "01", PaymentStatus.Pending)]
    [InlineData("00", "02", "00", PaymentStatus.Refunded)]
    [InlineData("00", "02", "05", PaymentStatus.Success)]
    [InlineData("00", "03", "00", PaymentStatus.Success)]
    [InlineData("91", null, null, PaymentStatus.Unknown)]
    [InlineData("99", "01", "00", PaymentStatus.Unknown)]
    public void Maps_queries(string? response, string? type, string? transaction, PaymentStatus expected) =>
        VnPayResultCodes.ToQueryStatus(response, type, transaction).ShouldBe(expected);

    [Theory]
    [InlineData("00", "00", PaymentStatus.Success)]
    [InlineData("00", "05", PaymentStatus.Pending)]
    [InlineData("00", "06", PaymentStatus.Pending)]
    [InlineData("00", "09", PaymentStatus.Failed)]
    [InlineData("94", null, PaymentStatus.Pending)]
    [InlineData("95", null, PaymentStatus.Failed)]
    [InlineData("99", null, PaymentStatus.Unknown)]
    public void Maps_refunds(string? response, string? transaction, PaymentStatus expected) =>
        VnPayResultCodes.ToRefundStatus(response, transaction).ShouldBe(expected);
}
