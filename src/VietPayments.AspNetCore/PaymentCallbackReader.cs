using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace VietPayments.AspNetCore;

/// <summary>
/// Reads gateway callbacks into the field map expected by <see cref="IPaymentGateway.VerifyCallback"/>.
/// Values keep their original text form, which is what gateways sign.
/// </summary>
public static class PaymentCallbackReader
{
    /// <summary>Reads a JSON object body (for example a MoMo IPN).</summary>
    /// <param name="request">The incoming request.</param>
    /// <param name="ct">A token to cancel reading.</param>
    /// <returns>The fields, or <see langword="null"/> when the body is not a JSON object.</returns>
    public static async Task<IReadOnlyDictionary<string, string>?> ReadJsonAsync(HttpRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                fields[property.Name] = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString()!,
                    JsonValueKind.Null => "",
                    // Numbers keep their exact JSON text (1000 stays "1000"), which is what gets signed.
                    _ => property.Value.GetRawText(),
                };
            }

            return fields;
        }
    }

    /// <summary>Reads the query string (for example a return URL). Repeated keys keep their first value.</summary>
    /// <param name="request">The incoming request.</param>
    /// <returns>The fields.</returns>
    public static IReadOnlyDictionary<string, string> ReadQuery(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Query.ToDictionary(q => q.Key, q => q.Value.FirstOrDefault() ?? "", StringComparer.Ordinal);
    }
}
