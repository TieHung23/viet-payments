using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Options;
using VietPayments.Momo.Models;
using VietPayments.Momo.Signing;
using VietPayments.Signing;

namespace VietPayments.Momo;

internal sealed class MomoClient : IMomoClient
{
    private static readonly Uri SandboxBaseUrl = new("https://test-payment.momo.vn/v2/gateway/api/");
    private static readonly Uri ProductionBaseUrl = new("https://payment.momo.vn/v2/gateway/api/");

    private readonly HttpClient _http;
    private readonly MomoOptions _options;
    private readonly Uri _baseUrl;

    public MomoClient(HttpClient http, IOptions<MomoOptions> options)
    {
        _http = http;
        _options = options.Value;
        _baseUrl = _options.Environment == PaymentEnvironment.Production ? ProductionBaseUrl : SandboxBaseUrl;
    }

    public string Name => "momo";

    public async Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var redirectUrl = request.ReturnUrl ?? _options.RedirectUrl ?? throw MissingUrl(nameof(MomoOptions.RedirectUrl));
        var ipnUrl = request.NotifyUrl ?? _options.IpnUrl ?? throw MissingUrl(nameof(MomoOptions.IpnUrl));

        var body = new MomoCreatePaymentRequest
        {
            PartnerCode = _options.PartnerCode,
            RequestId = NewRequestId(),
            Amount = request.Amount,
            OrderId = request.OrderId,
            OrderInfo = request.Description,
            RedirectUrl = redirectUrl.AbsoluteUri,
            IpnUrl = ipnUrl.AbsoluteUri,
            RequestType = "captureWallet",
            ExtraData = "",
            Lang = _options.Lang,
        };
        body = body with { Signature = MomoSignature.Sign(_options.SecretKey, MomoSignature.CreateRaw(_options.AccessKey, body)) };

        var (response, raw) = await PostAsync(
            "create", body, MomoJsonContext.Default.MomoCreatePaymentRequest, MomoJsonContext.Default.MomoCreatePaymentResponse, ct)
            .ConfigureAwait(false);

        var ok = response.ResultCode == 0 && !string.IsNullOrEmpty(response.PayUrl);
        return new CreatePaymentResult
        {
            IsSuccess = ok,
            OrderId = request.OrderId,
            PayUrl = ok ? response.PayUrl : null,
            QrCodeUrl = response.QrCodeUrl,
            DeepLink = response.Deeplink,
            ProviderCode = Code(response.ResultCode),
            ProviderMessage = response.Message,
            RawResponse = raw,
        };
    }

    public async Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrEmpty(request.OrderId);
        var body = new MomoQueryRequest
        {
            PartnerCode = _options.PartnerCode,
            RequestId = NewRequestId(),
            OrderId = request.OrderId,
            Lang = _options.Lang,
        };
        body = body with { Signature = MomoSignature.Sign(_options.SecretKey, MomoSignature.QueryRaw(_options.AccessKey, body)) };

        var (response, raw) = await PostAsync(
            "query", body, MomoJsonContext.Default.MomoQueryRequest, MomoJsonContext.Default.MomoQueryResponse, ct)
            .ConfigureAwait(false);

        var status = MomoResultCodes.ToPaymentStatus(response.ResultCode);
        var refunded = response.RefundTrans?.Where(t => t.ResultCode == 0).Sum(t => t.Amount) ?? 0;
        if (status == PaymentStatus.Success && response.Amount > 0 && refunded >= response.Amount)
        {
            status = PaymentStatus.Refunded;
        }

        return new PaymentStatusResult
        {
            OrderId = request.OrderId,
            Status = status,
            Amount = response.Amount > 0 ? response.Amount : null,
            TransactionId = TransactionId(response.TransId),
            ProviderCode = Code(response.ResultCode),
            ProviderMessage = response.Message,
            RawResponse = raw,
        };
    }

    public async Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!long.TryParse(request.TransactionId, NumberStyles.None, CultureInfo.InvariantCulture, out var transId))
        {
            throw new ArgumentException("MoMo transaction ids are numeric.", nameof(request));
        }

        if (request.RefundId is not { Length: > 0 and <= 50 })
        {
            throw new ArgumentException("MoMo refund ids must have 1 to 50 characters.", nameof(request));
        }

        // MoMo identifies a refund by a new orderId; the original payment is found through transId.
        var body = new MomoRefundRequest
        {
            PartnerCode = _options.PartnerCode,
            OrderId = request.RefundId,
            // The caller's id, so MoMo answers a retry with the first result instead of a duplicate error.
            RequestId = request.RefundId,
            Amount = request.Amount,
            TransId = transId,
            Lang = _options.Lang,
            Description = request.Description ?? "",
        };
        body = body with { Signature = MomoSignature.Sign(_options.SecretKey, MomoSignature.RefundRaw(_options.AccessKey, body)) };

        var (response, raw) = await PostAsync(
            "refund", body, MomoJsonContext.Default.MomoRefundRequest, MomoJsonContext.Default.MomoRefundResponse, ct)
            .ConfigureAwait(false);

        return new RefundResult
        {
            RefundId = request.RefundId,
            Status = MomoResultCodes.ToRefundStatus(response.ResultCode),
            Amount = response.Amount > 0 ? response.Amount : null,
            TransactionId = TransactionId(response.TransId),
            ProviderCode = Code(response.ResultCode),
            ProviderMessage = response.Message,
            RawResponse = raw,
        };
    }

    public CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (!data.TryGetValue("signature", out var signature) || string.IsNullOrEmpty(signature))
        {
            return CallbackVerificationResult.Invalid("Missing signature.");
        }

        // Only signed fields are read, and only after the signature checks out.
        var raw = MomoSignature.IpnRaw(_options.AccessKey, data);
        if (raw is null)
        {
            return CallbackVerificationResult.Invalid("Missing a signed field.");
        }

        if (!PaymentSignature.HexEquals(MomoSignature.Sign(_options.SecretKey, raw), signature))
        {
            return CallbackVerificationResult.Invalid("Invalid signature.");
        }

        if (data["partnerCode"] != _options.PartnerCode)
        {
            return CallbackVerificationResult.Invalid("Partner code does not match.");
        }

        if (!long.TryParse(data["amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
        {
            return CallbackVerificationResult.Invalid("Invalid amount.");
        }

        int? resultCode = int.TryParse(data["resultCode"], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var code) ? code : null;
        return new CallbackVerificationResult
        {
            IsValid = true,
            OrderId = data["orderId"],
            Amount = amount,
            Status = MomoResultCodes.ToPaymentStatus(resultCode),
            TransactionId = string.IsNullOrEmpty(data["transId"]) ? null : data["transId"],
            ProviderCode = data["resultCode"],
            ProviderMessage = data["message"],
        };
    }

    // MoMo answers request errors (4xx) with a JSON body carrying resultCode: those are returned as results.
    // No resultCode, a 5xx, or a transport failure is a communication error.
    private async Task<(TResponse Response, string Raw)> PostAsync<TRequest, TResponse>(
        string path,
        TRequest body,
        JsonTypeInfo<TRequest> requestType,
        JsonTypeInfo<TResponse> responseType,
        CancellationToken ct)
        where TResponse : class, IMomoResponse
    {
        HttpResponseMessage httpResponse;
        try
        {
            httpResponse = await _http.PostAsJsonAsync(new Uri(_baseUrl, path), body, requestType, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new PaymentGatewayException(Name, $"MoMo /{path} request failed.", innerException: ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new PaymentGatewayException(Name, $"MoMo /{path} request timed out.", innerException: ex);
        }

        using (httpResponse)
        {
            var raw = await httpResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            TResponse? response = null;
            try
            {
                response = JsonSerializer.Deserialize(raw, responseType);
            }
            catch (JsonException)
            {
            }

            if (response?.ResultCode is null || (int)httpResponse.StatusCode >= 500)
            {
                throw new PaymentGatewayException(
                    Name, $"MoMo /{path} returned HTTP {(int)httpResponse.StatusCode} without a readable result.", Code(response?.ResultCode));
            }

            return (response, raw);
        }
    }

    private PaymentGatewayException MissingUrl(string option) =>
        new(Name, $"No URL given: set MomoOptions.{option} or pass it in the request.");

    private static string NewRequestId() => Guid.NewGuid().ToString("N");

    private static string? Code(int? resultCode) => resultCode?.ToString(CultureInfo.InvariantCulture);

    private static string? TransactionId(long transId) => transId > 0 ? transId.ToString(CultureInfo.InvariantCulture) : null;
}
