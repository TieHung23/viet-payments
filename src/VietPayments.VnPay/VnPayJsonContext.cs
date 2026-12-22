using System.Text.Json.Serialization;

namespace VietPayments.VnPay;

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class VnPayJsonContext : JsonSerializerContext;
