namespace VietPayments;

/// <summary>
/// Selects which gateway endpoint a client talks to.
/// </summary>
public enum PaymentEnvironment
{
    /// <summary>The gateway's test environment. No real money moves.</summary>
    Sandbox,

    /// <summary>The gateway's live environment.</summary>
    Production,
}
