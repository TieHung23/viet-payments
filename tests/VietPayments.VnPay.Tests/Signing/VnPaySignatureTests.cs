using VietPayments.VnPay.Signing;

namespace VietPayments.VnPay.Tests.Signing;

// Inputs come from the example URLs in the official docs, which do not publish their key.
// Expected signatures: printf '%s' "$RAW" | openssl dgst -sha512 -hmac "test-secret-key-not-real"
public class VnPaySignatureTests
{
    private const string Key = "test-secret-key-not-real";

    [Fact]
    public void Payment_url_matches_the_docs_example()
    {
        // Deliberately unsorted; the empty field must be left out.
        var raw = VnPaySignature.UrlRaw(new Dictionary<string, string>
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_TxnRef"] = "5",
            ["vnp_BankCode"] = "",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = "DEMOV210",
            ["vnp_Amount"] = "1806000",
            ["vnp_CurrCode"] = "VND",
            ["vnp_OrderInfo"] = "Thanh toan don hang :5",
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = "https://domainmerchant.vn/ReturnUrl",
            ["vnp_IpAddr"] = "127.0.0.1",
            ["vnp_CreateDate"] = "20210801153333",
        });

        raw.ShouldBe("vnp_Amount=1806000&vnp_Command=pay&vnp_CreateDate=20210801153333&vnp_CurrCode=VND&vnp_IpAddr=127.0.0.1&vnp_Locale=vn&vnp_OrderInfo=Thanh+toan+don+hang+%3A5&vnp_OrderType=other&vnp_ReturnUrl=https%3A%2F%2Fdomainmerchant.vn%2FReturnUrl&vnp_TmnCode=DEMOV210&vnp_TxnRef=5&vnp_Version=2.1.0");
        VnPaySignature.Sign(Key, raw).ShouldBe("993f3f11b71cdcadc3e7a54c76c5d262b930ebf6422eaabec8066683060731b26fd46668211683508f89bf6ced11182a12f74ac6b6b40dc724a83622b7be473e");
    }

    [Fact]
    public void Query_request_uses_the_documented_order()
    {
        var raw = VnPaySignature.ApiRaw(
            new Dictionary<string, string>
            {
                ["vnp_OrderInfo"] = "Truy van 5",
                ["vnp_IpAddr"] = "127.0.0.1",
                ["vnp_CreateDate"] = "20210801160000",
                ["vnp_TransactionDate"] = "20210801153333",
                ["vnp_TxnRef"] = "5",
                ["vnp_TmnCode"] = "DEMOV210",
                ["vnp_Command"] = "querydr",
                ["vnp_Version"] = "2.1.0",
                ["vnp_RequestId"] = "r1",
            },
            VnPaySignature.QueryFields);

        raw.ShouldBe("r1|2.1.0|querydr|DEMOV210|5|20210801153333|20210801160000|127.0.0.1|Truy van 5");
        VnPaySignature.Sign(Key, raw).ShouldBe("1d3dda3272302b47c4ee2c96342cd51ac1de680bbcb56febbb535524659f4514ec60218d838b06e437c390407a2c30432ace7206a57d2d6f7924fc378bd518dc");
    }

    [Fact]
    public void Refund_request_uses_the_documented_order()
    {
        var raw = VnPaySignature.ApiRaw(
            new Dictionary<string, string>
            {
                ["vnp_OrderInfo"] = "Hoan tien 5",
                ["vnp_IpAddr"] = "127.0.0.1",
                ["vnp_CreateDate"] = "20210801160000",
                ["vnp_CreateBy"] = "VietPayments",
                ["vnp_TransactionDate"] = "20210801153333",
                ["vnp_TransactionNo"] = "14226112",
                ["vnp_Amount"] = "1000000",
                ["vnp_TxnRef"] = "5",
                ["vnp_TransactionType"] = "03",
                ["vnp_TmnCode"] = "DEMOV210",
                ["vnp_Command"] = "refund",
                ["vnp_Version"] = "2.1.0",
                ["vnp_RequestId"] = "r1",
            },
            VnPaySignature.RefundFields);

        raw.ShouldBe("r1|2.1.0|refund|DEMOV210|03|5|1000000|14226112|20210801153333|VietPayments|20210801160000|127.0.0.1|Hoan tien 5");
        VnPaySignature.Sign(Key, raw).ShouldBe("d0c642755fd5791498fc476cb90f30c1fd0578844028ebb259af17015082ba43aa69781b723c071c6e39729621750917c04381eaae7c8d2bc04699717d0835b1");
    }

    // The two response strings, copied from the docs (vnp_ prefix removed).
    [Fact]
    public void Response_fields_follow_the_docs()
    {
        string.Join('|', VnPaySignature.QueryResponseFields).Replace("vnp_", "", StringComparison.Ordinal).ShouldBe(
            "ResponseId|Command|ResponseCode|Message|TmnCode|TxnRef|Amount|BankCode|PayDate|TransactionNo|TransactionType|TransactionStatus|OrderInfo|PromotionCode|PromotionAmount");
        string.Join('|', VnPaySignature.RefundResponseFields).Replace("vnp_", "", StringComparison.Ordinal).ShouldBe(
            "ResponseId|Command|ResponseCode|Message|TmnCode|TxnRef|Amount|BankCode|PayDate|TransactionNo|TransactionType|TransactionStatus|OrderInfo");
    }
}
