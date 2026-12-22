namespace VietPayments.VnPay.Tests;

public class VnPayTextTests
{
    [Theory]
    [InlineData("Thanh toán đơn hàng DH-001", "Thanh toan don hang DH-001")]
    [InlineData("ĐẶT CỌC: 100,000 VND.", "DAT COC: 100,000 VND.")]
    [InlineData("a & b=c  <x>?#%\n🎉 d", "a b c x d")]
    [InlineData("🎉", "")]
    public void Removes_diacritics_and_special_characters(string input, string expected) =>
        VnPayText.ToOrderInfo(input).ShouldBe(expected);

    [Fact]
    public void Truncates_to_255_characters() => VnPayText.ToOrderInfo(new string('ă', 300)).ShouldBe(new string('a', 255));
}
