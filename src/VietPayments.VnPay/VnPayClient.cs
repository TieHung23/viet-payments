using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using VietPayments.Signing;
using VietPayments.VnPay.Signing;

namespace VietPayments.VnPay;

internal sealed class VnPayClient : IVnPayClient
{
    private const string Version = "2.1.0";
    private const string DateFormat = "yyyyMMddHHmmss";
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly HttpClient _http;
    private readonly VnPayOptions _options;
    private readonly TimeProvider _time;
    private readonly string _payUrl;
    private readonly Uri _apiUrl;

    public VnPayClient(HttpClient http, IOptions<VnPayOptions> options, TimeProvider time)
    {
        _http = http;
        _options = options.Value;
        _time = time;
        var production = _options.Environment == PaymentEnvironment.Production;
        _payUrl = production ? "https://pay.vnpay.vn/vpcpay.html" : "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
        _apiUrl = new Uri(production
            ? "https://merchant.vnpay.vn/merchant_webapi/api/transaction"
            : "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction");
    }

    public string Name => "vnpay";

    // No network call: VNPay payments start from a signed URL. VNPay reports a bad request on its own page.
    public Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();
        if (request.OrderId is not { Length: > 0 and <= 100 })
        {
            throw new ArgumentException("VNPay order ids must have 1 to 100 characters.", nameof(request));
        }

        if (request.Amount <= 0)
        {
            throw new ArgumentException("The amount must be positive.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ClientIpAddress))
        {
            throw new ArgumentException("VNPay requires ClientIpAddress.", nameof(request));
        }

        var orderInfo = VnPayText.ToOrderInfo(request.Description);
        if (orderInfo.Length == 0)
        {
            throw new ArgumentException("VNPay requires a description with letters or digits.", nameof(request));
        }

        var returnUrl = request.ReturnUrl ?? _options.ReturnUrl
            ?? throw new PaymentGatewayException(Name, "No URL given: set VnPayOptions.ReturnUrl or pass it in the request.");

        var now = Now();
        var raw = VnPaySignature.UrlRaw(new Dictionary<string, string>
        {
            ["vnp_Version"] = Version,
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = _options.TmnCode,
            ["vnp_Amount"] = ToVnPayAmount(request.Amount),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = request.OrderId,
            ["vnp_OrderInfo"] = orderInfo,
            ["vnp_OrderType"] = _options.OrderType,
            ["vnp_Locale"] = _options.Locale,
            ["vnp_ReturnUrl"] = returnUrl.AbsoluteUri,
            ["vnp_IpAddr"] = request.ClientIpAddress,
            ["vnp_CreateDate"] = FormatDate(now),
            ["vnp_ExpireDate"] = FormatDate(now + _options.ExpireAfter),
        });

        return Task.FromResult(new CreatePaymentResult
        {
            IsSuccess = true,
            OrderId = request.OrderId,
            PayUrl = $"{_payUrl}?{raw}&vnp_SecureHash={VnPaySignature.Sign(_options.HashSecret, raw)}",
            CreatedAt = now,
            RawResponse = "",
        });
    }

    public async Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrEmpty(request.OrderId);
        if (request.CreatedAt is not { } createdAt)
        {
            throw new ArgumentException("VNPay requires CreatedAt: pass the stored CreatePaymentResult.CreatedAt.", nameof(request));
        }

        var (response, raw) = await PostAsync(
            new Dictionary<string, string>
            {
                ["vnp_RequestId"] = Guid.NewGuid().ToString("N"),
                ["vnp_Version"] = Version,
                ["vnp_Command"] = "querydr",
                ["vnp_TmnCode"] = _options.TmnCode,
                ["vnp_TxnRef"] = request.OrderId,
                ["vnp_OrderInfo"] = VnPayText.ToOrderInfo($"Truy van {request.OrderId}"),
                ["vnp_TransactionDate"] = FormatDate(createdAt),
                ["vnp_CreateDate"] = FormatDate(Now()),
                ["vnp_IpAddr"] = _options.ServerIpAddress,
            },
            VnPaySignature.QueryFields,
            VnPaySignature.QueryResponseFields,
            ct).ConfigureAwait(false);

        var code = response["vnp_ResponseCode"];
        var transactionStatus = response.GetValueOrDefault("vnp_TransactionStatus");
        return new PaymentStatusResult
        {
            OrderId = request.OrderId,
            Status = VnPayResultCodes.ToQueryStatus(code, response.GetValueOrDefault("vnp_TransactionType"), transactionStatus),
            Amount = FromVnPayAmount(response.GetValueOrDefault("vnp_Amount")),
            TransactionId = TransactionId(response.GetValueOrDefault("vnp_TransactionNo")),
            ProviderCode = code == "00" ? transactionStatus : code,
            ProviderMessage = response.GetValueOrDefault("vnp_Message"),
            RawResponse = raw,
        };
    }

    public async Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.PaymentCreatedAt is not { } createdAt)
        {
            throw new ArgumentException("VNPay requires PaymentCreatedAt: pass the stored CreatePaymentResult.CreatedAt.", nameof(request));
        }

        if (request.PaymentAmount is not { } paid)
        {
            throw new ArgumentException("VNPay requires PaymentAmount, to tell a full refund from a partial one.", nameof(request));
        }

        if (request.Amount <= 0 || request.Amount > paid)
        {
            throw new ArgumentException("The refund must be positive and at most the paid amount.", nameof(request));
        }

        if (request.RefundId is not { Length: > 0 and <= 32 })
        {
            throw new ArgumentException("VNPay refund ids must have 1 to 32 characters.", nameof(request));
        }

        var (response, raw) = await PostAsync(
            new Dictionary<string, string>
            {
                // The caller's id, so VNPay sees a retry as the same request.
                ["vnp_RequestId"] = request.RefundId,
                ["vnp_Version"] = Version,
                ["vnp_Command"] = "refund",
                ["vnp_TmnCode"] = _options.TmnCode,
                ["vnp_TransactionType"] = request.Amount == paid ? "02" : "03",
                ["vnp_TxnRef"] = request.OrderId,
                ["vnp_Amount"] = ToVnPayAmount(request.Amount),
                ["vnp_OrderInfo"] = VnPayText.ToOrderInfo(request.Description ?? $"Hoan tien {request.OrderId}"),
                ["vnp_TransactionNo"] = request.TransactionId,
                ["vnp_TransactionDate"] = FormatDate(createdAt),
                ["vnp_CreateBy"] = "VietPayments",
                ["vnp_CreateDate"] = FormatDate(Now()),
                ["vnp_IpAddr"] = _options.ServerIpAddress,
            },
            VnPaySignature.RefundFields,
            VnPaySignature.RefundResponseFields,
            ct).ConfigureAwait(false);

        var code = response["vnp_ResponseCode"];
        var transactionStatus = response.GetValueOrDefault("vnp_TransactionStatus");
        return new RefundResult
        {
            RefundId = request.RefundId,
            Status = VnPayResultCodes.ToRefundStatus(code, transactionStatus),
            Amount = FromVnPayAmount(response.GetValueOrDefault("vnp_Amount")),
            TransactionId = TransactionId(response.GetValueOrDefault("vnp_TransactionNo")),
            ProviderCode = code == "00" ? transactionStatus : code,
            ProviderMessage = response.GetValueOrDefault("vnp_Message"),
            RawResponse = raw,
        };
    }

    public CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (!data.TryGetValue("vnp_SecureHash", out var signature) || string.IsNullOrEmpty(signature))
        {
            return CallbackVerificationResult.Invalid("Missing signature.");
        }

        if (!PaymentSignature.HexEquals(VnPaySignature.Sign(_options.HashSecret, VnPaySignature.UrlRaw(data)), signature))
        {
            return CallbackVerificationResult.Invalid("Invalid signature.");
        }

        if (data.GetValueOrDefault("vnp_TmnCode") != _options.TmnCode)
        {
            return CallbackVerificationResult.Invalid("TmnCode does not match.");
        }

        var orderId = data.GetValueOrDefault("vnp_TxnRef");
        if (string.IsNullOrEmpty(orderId))
        {
            return CallbackVerificationResult.Invalid("Missing order id.");
        }

        if (FromVnPayAmount(data.GetValueOrDefault("vnp_Amount")) is not { } amount)
        {
            return CallbackVerificationResult.Invalid("Invalid amount.");
        }

        var responseCode = data.GetValueOrDefault("vnp_ResponseCode");
        var transactionStatus = data.GetValueOrDefault("vnp_TransactionStatus");
        return new CallbackVerificationResult
        {
            IsValid = true,
            OrderId = orderId,
            Amount = amount,
            Status = VnPayResultCodes.ToPaymentStatus(responseCode, transactionStatus),
            TransactionId = TransactionId(data.GetValueOrDefault("vnp_TransactionNo")),
            ProviderCode = responseCode == "00" ? transactionStatus : responseCode,
        };
    }

    // VNPay reports request errors through vnp_ResponseCode: those are returned as results.
    // No code, a 5xx, a transport failure or a forged success is a communication error.
    private async Task<(Dictionary<string, string> Response, string Raw)> PostAsync(
        Dictionary<string, string> body, string[] signedFields, string[] signedResponseFields, CancellationToken ct)
    {
        var command = body["vnp_Command"];
        body["vnp_SecureHash"] = VnPaySignature.Sign(_options.HashSecret, VnPaySignature.ApiRaw(body, signedFields));

        HttpResponseMessage httpResponse;
        try
        {
            httpResponse = await _http.PostAsJsonAsync(_apiUrl, body, VnPayJsonContext.Default.DictionaryStringString, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new PaymentGatewayException(Name, $"VNPay {command} request failed.", innerException: ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new PaymentGatewayException(Name, $"VNPay {command} request timed out.", innerException: ex);
        }

        using (httpResponse)
        {
            var raw = await httpResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var response = ReadFields(raw);
            var code = response?.GetValueOrDefault("vnp_ResponseCode");
            if (response is null || string.IsNullOrEmpty(code) || (int)httpResponse.StatusCode >= 500)
            {
                throw new PaymentGatewayException(
                    Name, $"VNPay {command} returned HTTP {(int)httpResponse.StatusCode} without a readable result.", code);
            }

            if (code == "00" && !PaymentSignature.HexEquals(
                VnPaySignature.Sign(_options.HashSecret, VnPaySignature.ApiRaw(response, signedResponseFields)),
                response.GetValueOrDefault("vnp_SecureHash")))
            {
                throw new PaymentGatewayException(Name, $"VNPay {command} response has an invalid signature.", code);
            }

            return (response, raw);
        }
    }

    // Keeps numbers in their exact JSON text, which is what gets signed.
    private static Dictionary<string, string>? ReadFields(string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.ValueKind != JsonValueKind.Object ? null : document.RootElement.EnumerateObject()
                .GroupBy(p => p.Name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last().Value.ToString(), StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Whole seconds in GMT+7, so the value returned to the caller formats back to the same vnp_CreateDate.
    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow().ToOffset(VietnamOffset);
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
    }

    private static string FormatDate(DateTimeOffset time) =>
        time.ToOffset(VietnamOffset).ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string ToVnPayAmount(long amount) => checked(amount * 100).ToString(CultureInfo.InvariantCulture);

    private static long? FromVnPayAmount(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) && amount % 100 == 0 ? amount / 100 : null;

    // VNPay sends 0 when no transaction was made.
    private static string? TransactionId(string? value) => value is null or "" or "0" ? null : value;
}
