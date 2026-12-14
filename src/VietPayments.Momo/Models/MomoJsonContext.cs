using System.Text.Json.Serialization;

namespace VietPayments.Momo.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MomoCreatePaymentRequest))]
[JsonSerializable(typeof(MomoCreatePaymentResponse))]
[JsonSerializable(typeof(MomoQueryRequest))]
[JsonSerializable(typeof(MomoQueryResponse))]
[JsonSerializable(typeof(MomoRefundRequest))]
[JsonSerializable(typeof(MomoRefundResponse))]
internal sealed partial class MomoJsonContext : JsonSerializerContext;
