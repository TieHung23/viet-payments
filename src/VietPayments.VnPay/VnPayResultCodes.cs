namespace VietPayments.VnPay;

// Maps VNPay codes to PaymentStatus. Tables and sources: docs/gateways/vnpay.md.
internal static class VnPayResultCodes
{
    // IPN and return URL. Success needs both codes to be 00.
    public static PaymentStatus ToPaymentStatus(string? responseCode, string? transactionStatus) => (responseCode, transactionStatus) switch
    {
        ("00", "00") => PaymentStatus.Success,
        ("24", _) => PaymentStatus.Cancelled,
        // The customer was charged but the payment is suspicious or reversed: a person must check.
        ("07", _) or (_, "04" or "07") => PaymentStatus.Unknown,
        (_, "01") => PaymentStatus.Pending,
        ("09" or "10" or "11" or "12" or "13" or "51" or "65" or "75" or "79" or "99", _) or (_, "02") => PaymentStatus.Failed,
        _ => PaymentStatus.Unknown,
    };

    // Query. Types 02 and 03 are refunds, which only exist for a payment that succeeded.
    public static PaymentStatus ToQueryStatus(string? responseCode, string? transactionType, string? transactionStatus) =>
        (responseCode, transactionType, transactionStatus) switch
        {
            ("00", "02", "00") => PaymentStatus.Refunded,
            ("00", "02" or "03", _) => PaymentStatus.Success,
            ("00", _, _) => ToPaymentStatus(responseCode, transactionStatus),
            _ => PaymentStatus.Unknown,
        };

    public static PaymentStatus ToRefundStatus(string? responseCode, string? transactionStatus) => (responseCode, transactionStatus) switch
    {
        ("00", "00") => PaymentStatus.Success,
        ("00", "02" or "09") => PaymentStatus.Failed,
        // 94: this refund was already requested and is being processed.
        ("00", _) or ("94", _) => PaymentStatus.Pending,
        ("02" or "03" or "91" or "95" or "97", _) => PaymentStatus.Failed,
        // 99 and unlisted codes do not prove that nothing was refunded.
        _ => PaymentStatus.Unknown,
    };
}
