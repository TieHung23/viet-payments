using VietPayments.Signing;

namespace VietPayments.Core.Tests.Signing;

public class PaymentSignatureTests
{
    // RFC 4231, test case 2.
    private const string RfcKey = "Jefe";
    private const string RfcData = "what do ya want for nothing?";

    // Expected values: printf '%s' "Thanh toán đơn hàng #123" | openssl dgst -sha256 -hmac "test-secret-key"
    // (and -sha512). Checks that data is signed as UTF-8.
    private const string VietnameseKey = "test-secret-key";
    private const string VietnameseData = "Thanh toán đơn hàng #123";

    [Fact]
    public void HmacSha256Hex_matches_rfc4231_vector() =>
        PaymentSignature.HmacSha256Hex(RfcKey, RfcData)
            .ShouldBe("5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843");

    [Fact]
    public void HmacSha512Hex_matches_rfc4231_vector() =>
        PaymentSignature.HmacSha512Hex(RfcKey, RfcData)
            .ShouldBe("164b7a7bfcf819e2e395fbe73b56e0a387bd64222e831fd610270cd7ea2505549758bf75c05a994a6d034f65f8f0e6fdcaeab1a34d4a6b4b636e070a38bce737");

    [Fact]
    public void HmacSha256Hex_signs_vietnamese_text_as_utf8() =>
        PaymentSignature.HmacSha256Hex(VietnameseKey, VietnameseData)
            .ShouldBe("4a389d96dcca64b64f13c09e00ae68c50fb4464f02f517c558358f8d7a2ec090");

    [Fact]
    public void HmacSha512Hex_signs_vietnamese_text_as_utf8() =>
        PaymentSignature.HmacSha512Hex(VietnameseKey, VietnameseData)
            .ShouldBe("34f80ba12ac5fc25002104ef672a93fa6dba9d30be4c81c72062c9322a63bae8d6f1dd2373a62a5702ae90824e27419651edbd3f89bbd467bb729c530f4ac337");

    [Fact]
    public void HmacSha256Hex_changes_when_data_changes() =>
        PaymentSignature.HmacSha256Hex(RfcKey, "amount=10000")
            .ShouldNotBe(PaymentSignature.HmacSha256Hex(RfcKey, "amount=10001"));

    [Theory]
    [InlineData("5bdcc146bf60", "5bdcc146bf60", true)]
    [InlineData("5bdcc146bf60", "5BDCC146BF60", true)]
    [InlineData("5bdcc146bf60", "5bdcc146bf61", false)]
    [InlineData("5bdcc146bf60", "5bdcc146bf6", false)]
    [InlineData("5bdcc146bf60", "", false)]
    [InlineData("", "", false)]
    [InlineData("5bdcc146bf60", null, false)]
    [InlineData(null, null, false)]
    public void HexEquals_compares_ignoring_case(string? expected, string? actual, bool equal) =>
        PaymentSignature.HexEquals(expected, actual).ShouldBe(equal);
}
