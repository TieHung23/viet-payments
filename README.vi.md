# VietPayments

[English](README.md) | **Tiếng Việt**

> **Không chính thức (Unofficial).** Dự án này không liên kết, không được bảo trợ hay hỗ trợ bởi MoMo, ZaloPay, VNPay hay bất kỳ nhà cung cấp thanh toán nào. Mọi thương hiệu thuộc về chủ sở hữu tương ứng.

Bộ thư viện .NET để tích hợp các cổng thanh toán Việt Nam qua một interface chung, giúp ứng dụng đổi hoặc thêm cổng mà không phải viết lại code nghiệp vụ.

**Trạng thái:** đang phát triển giai đoạn đầu (`0.1.0-alpha`). Đã có MoMo; ZaloPay và VNPay đang lên kế hoạch. Chưa có package nào sẵn sàng cho production.

## Các package

| Package | Trạng thái | Mô tả |
|---------|------------|-------|
| `VietPayments.Core` | ✅ | Abstraction dùng chung (`IPaymentGateway`), model, helper ký, lỗi |
| `VietPayments.Momo` | ✅ | MoMo API v2 (thanh toán một lần `captureWallet`) |
| `VietPayments.AspNetCore` | ✅ | Đọc callback và endpoint IPN cho ASP.NET Core |
| `VietPayments.ZaloPay` | Dự kiến | ZaloPay API v2 |
| `VietPayments.VnPay` | Dự kiến | VNPay v2.1.0 |

Hỗ trợ `net8.0` và `net10.0`.

## Bắt đầu nhanh (MoMo)

### 1. Cấu hình

Không đưa thông tin xác thực vào source code:

```bash
dotnet user-secrets set "VietPayments:Momo:PartnerCode" "<partner code>"
dotnet user-secrets set "VietPayments:Momo:AccessKey" "<access key>"
dotnet user-secrets set "VietPayments:Momo:SecretKey" "<secret key>"
```

```csharp
builder.Services.AddMomo(o =>
{
    builder.Configuration.GetSection("VietPayments:Momo").Bind(o);
    // o.Environment = PaymentEnvironment.Production;  // mặc định là Sandbox
    // o.RedirectUrl = new Uri("https://shop.example/payments/momo/return");
    // o.IpnUrl = new Uri("https://shop.example/payments/momo/ipn");  // MoMo phải gọi tới được
});
```

Cấu hình được kiểm tra ngay khi ứng dụng khởi động. `AddMomo` đăng ký `IMomoClient`, đồng thời có thể lấy ra dưới dạng `IPaymentGateway`.

### 2. Tạo thanh toán

```csharp
var payment = await momo.CreatePaymentAsync(new CreatePaymentRequest
{
    OrderId = order.Id,   // duy nhất; chỉ gồm chữ, số, '-', '_', '.'
    Amount = 50_000,      // VND
    Description = "Thanh toán đơn hàng " + order.Id,
}, ct);

if (payment.IsSuccess)
{
    return Results.Redirect(payment.PayUrl);   // ngoài ra có payment.DeepLink, payment.QrCodeUrl
}
// MoMo từ chối: xem payment.ProviderCode / payment.ProviderMessage.
```

Khi cổng thanh toán từ chối, lý do nằm trong kết quả trả về. Lỗi mạng, timeout hoặc response không đọc được sẽ ném `PaymentGatewayException`.

### 3. Nhận IPN

Cài đặt `IPaymentNotificationHandler` trên database của bạn, rồi map endpoint:

```csharp
builder.Services.AddScoped<IPaymentNotificationHandler, OrderPayments>();
app.MapPaymentNotification("/payments/momo/ipn", "momo");

class OrderPayments(ShopDb db) : IPaymentNotificationHandler
{
    public async Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
        await db.Orders.Where(o => o.Id == orderId)
            .Select(o => new PaymentOrder(o.Amount, o.Status != OrderStatus.Pending))
            .SingleOrDefaultAsync(ct);

    // Chỉ được gọi khi đơn còn mở. Cập nhật có điều kiện, vì cùng một IPN có thể tới hai lần cùng lúc.
    public Task HandleAsync(string gateway, CallbackVerificationResult n, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == n.OrderId && o.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, n.Status == PaymentStatus.Success ? OrderStatus.Paid : OrderStatus.Failed), ct);
}
```

Endpoint kiểm tra chữ ký trước tiên, từ chối đơn không tồn tại và số tiền khác với dữ liệu của bạn, xác nhận lại các đơn đã hoàn tất mà không cập nhật lần nữa, và trả `204` như MoMo yêu cầu.

### 4. Return URL, truy vấn và hoàn tiền

```csharp
// Redirect của khách KHÔNG phải bằng chứng thanh toán. Kiểm tra chữ ký rồi hỏi lại MoMo:
var redirect = momo.VerifyCallback(PaymentCallbackReader.ReadQuery(request));
var status = await momo.QueryAsync(new QueryPaymentRequest { OrderId = redirect.OrderId! }, ct);   // Pending, Success, Failed, Cancelled, Refunded

var refund = await momo.RefundAsync(new RefundRequest
{
    OrderId = order.Id,
    TransactionId = order.MomoTransId,   // lấy từ IPN (TransactionId)
    RefundId = "RF-" + order.Id,         // dùng lại đúng mã này khi thử lại
    Amount = 20_000,                     // nhỏ hơn số đã trả nếu hoàn một phần
}, ct);
```

## Lưu ý bảo mật

- **Return URL không phải nguồn sự thật.** Redirect của trình duyệt sau khi thanh toán có thể bị giả mạo hoặc không bao giờ tới. Chỉ tin callback/IPN đã xác thực chữ ký, hoặc kết quả từ API truy vấn của cổng thanh toán.
- Luôn đối chiếu **số tiền** và **mã đơn** trong callback với dữ liệu trong database của bạn. `MapPaymentNotification` làm việc này thông qua `IPaymentNotificationHandler` của bạn.
- Callback/IPN có thể được gửi nhiều lần. Hãy xử lý idempotent: đơn đã thanh toán thì xác nhận lại, không cập nhật lần nữa.
- Không commit thông tin xác thực của cổng thanh toán. Dùng `dotnet user-secrets` hoặc biến môi trường.

## Sample

[`samples/VietPayments.Sample.Web`](samples/VietPayments.Sample.Web) chạy toàn bộ luồng MoMo với kho đơn hàng trong bộ nhớ. Đặt ba secret ở trên cho project này, trỏ `VietPayments:Momo:IpnUrl` tới một tunnel công khai dẫn về ứng dụng, rồi chạy:

```bash
dotnet run --project samples/VietPayments.Sample.Web
```

```bash
curl -X POST http://localhost:5000/orders -H "Content-Type: application/json" -d '{"amount":50000}'
```

## Build và test

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"
```

Integration test gọi sandbox MoMo và tự bỏ qua nếu chưa đặt `VIETPAYMENTS_MOMO_PARTNER_CODE`, `VIETPAYMENTS_MOMO_ACCESS_KEY` và `VIETPAYMENTS_MOMO_SECRET_KEY`:

```bash
dotnet test --filter-trait "Category=Integration"
```

## Giấy phép

[MIT](LICENSE)
