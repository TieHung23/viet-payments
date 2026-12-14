using System.Diagnostics.CodeAnalysis;

namespace VietPayments;

/// <summary>
/// The result of verifying a callback/IPN or a return URL.
/// Fields are only filled when the signature is valid.
/// </summary>
/// <remarks>
/// A valid signature does not finish the job: the application must still compare
/// <see cref="OrderId"/> and <see cref="Amount"/> with its own records, and handle
/// repeated notifications for an order that is already paid.
/// </remarks>
public sealed record CallbackVerificationResult
{
    /// <summary>Whether the signature is valid and the data comes from the gateway.</summary>
    [MemberNotNullWhen(true, nameof(OrderId), nameof(Amount))]
    public required bool IsValid { get; init; }

    /// <summary>Why verification failed. Set when <see cref="IsValid"/> is <see langword="false"/>.</summary>
    public string? Error { get; init; }

    /// <summary>The merchant's order id.</summary>
    public string? OrderId { get; init; }

    /// <summary>The amount in VND, as signed by the gateway.</summary>
    public long? Amount { get; init; }

    /// <summary>The normalized payment status.</summary>
    public PaymentStatus Status { get; init; } = PaymentStatus.Unknown;

    /// <summary>The gateway's transaction id.</summary>
    public string? TransactionId { get; init; }

    /// <summary>The gateway's original result code.</summary>
    public string? ProviderCode { get; init; }

    /// <summary>The gateway's original message.</summary>
    public string? ProviderMessage { get; init; }

    /// <summary>Creates a failed verification result.</summary>
    /// <param name="error">Why verification failed.</param>
    public static CallbackVerificationResult Invalid(string error) => new() { IsValid = false, Error = error };
}
