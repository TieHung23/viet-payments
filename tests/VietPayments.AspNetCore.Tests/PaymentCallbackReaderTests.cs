using Microsoft.AspNetCore.Http;

namespace VietPayments.AspNetCore.Tests;

public class PaymentCallbackReaderTests
{
    [Fact]
    public async Task ReadJson_keeps_the_exact_text_of_every_value()
    {
        var context = TestHttp.Post("""
            {"amount":1000,"transId":4088878653,"resultCode":0,"message":"Thành công","extraData":"","flag":true,"none":null}
            """);

        var fields = await PaymentCallbackReader.ReadJsonAsync(context.Request, TestContext.Current.CancellationToken);

        fields.ShouldNotBeNull();
        fields["amount"].ShouldBe("1000");
        fields["transId"].ShouldBe("4088878653");
        fields["resultCode"].ShouldBe("0");
        fields["message"].ShouldBe("Thành công");
        fields["extraData"].ShouldBe("");
        fields["flag"].ShouldBe("true");
        fields["none"].ShouldBe("");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("")]
    public async Task ReadJson_returns_null_for_anything_but_a_json_object(string body) =>
        (await PaymentCallbackReader.ReadJsonAsync(TestHttp.Post(body).Request, TestContext.Current.CancellationToken)).ShouldBeNull();

    [Fact]
    public void ReadQuery_takes_the_first_value_of_each_key()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?orderId=DH-1&amount=1000&orderId=DH-2&message=Th%C3%A0nh+c%C3%B4ng");

        var fields = PaymentCallbackReader.ReadQuery(context.Request);

        fields["orderId"].ShouldBe("DH-1");
        fields["amount"].ShouldBe("1000");
        fields["message"].ShouldBe("Thành công");
    }
}
