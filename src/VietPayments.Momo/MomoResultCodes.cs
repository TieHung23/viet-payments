namespace VietPayments.Momo;

// Maps MoMo resultCode to PaymentStatus. Table and sources: docs/gateways/momo.md.
internal static class MomoResultCodes
{
    public static PaymentStatus ToPaymentStatus(int? code) => code switch
    {
        0 or 9000 => PaymentStatus.Success,
        1000 or 7000 or 7002 => PaymentStatus.Pending,
        1003 or 1006 or 1017 => PaymentStatus.Cancelled,
        1001 or 1002 or 1004 or 1005 or 1007 or 1026 or 4001 or 4002 or 4100 or 98 or 99 => PaymentStatus.Failed,
        _ => PaymentStatus.Unknown,
    };

    // A refund either went through, is still being processed, or did not happen.
    public static PaymentStatus ToRefundStatus(int? code) => code switch
    {
        0 => PaymentStatus.Success,
        1000 or 7000 or 7002 => PaymentStatus.Pending,
        _ => PaymentStatus.Failed,
    };
}
