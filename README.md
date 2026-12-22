# VietPayments

**English** | [Tiếng Việt](README.vi.md)

> **Unofficial.** This project is not affiliated with, endorsed by, or supported by MoMo, ZaloPay, VNPay or any other payment provider. All trademarks belong to their respective owners.

.NET libraries for integrating Vietnamese payment gateways behind one shared interface, so an application can switch or add gateways without rewriting its business code.

**Status:** early development (`0.1.0-alpha`). MoMo and VNPay are implemented; ZaloPay is planned. No package is ready for production yet.

**[Tutorial and AI agent prompt](https://tiehung23.github.io/viet-payments/)**: paste one prompt into your coding agent, or build it step by step.

## Packages

| Package | Status | Description |
|---------|--------|-------------|
| `VietPayments.Core` | ✅ | Shared abstractions (`IPaymentGateway`), models, signing helpers, errors |
| `VietPayments.Momo` | ✅ | MoMo API v2 (one-time `captureWallet` payments) |
| `VietPayments.AspNetCore` | ✅ | Callback reader and IPN endpoint for ASP.NET Core |
| `VietPayments.ZaloPay` | Planned | ZaloPay API v2 |
| `VietPayments.VnPay` | ✅ | VNPay PAY v2.1.0 (query and refund not yet confirmed against the live sandbox) |

Targets `net8.0` and `net10.0`.

## Quick start (MoMo)

### 1. Configure

Keep credentials out of source control:

```bash
dotnet user-secrets set "VietPayments:Momo:PartnerCode" "<partner code>"
dotnet user-secrets set "VietPayments:Momo:AccessKey" "<access key>"
dotnet user-secrets set "VietPayments:Momo:SecretKey" "<secret key>"
```

```csharp
builder.Services.AddMomo(o =>
{
    builder.Configuration.GetSection("VietPayments:Momo").Bind(o);
    // o.Environment = PaymentEnvironment.Production;  // Sandbox by default
    // o.RedirectUrl = new Uri("https://shop.example/payments/momo/return");
    // o.IpnUrl = new Uri("https://shop.example/payments/momo/ipn");  // must be reachable by MoMo
});
```

Options are validated when the app starts. `AddMomo` registers `IMomoClient`, which is also resolvable as `IPaymentGateway`.

### 2. Create a payment

```csharp
var payment = await momo.CreatePaymentAsync(new CreatePaymentRequest
{
    OrderId = order.Id,   // unique; letters, digits, '-', '_', '.'
    Amount = 50_000,      // VND
    Description = "Thanh toán đơn hàng " + order.Id,
}, ct);

if (payment.IsSuccess)
{
    return Results.Redirect(payment.PayUrl);   // also: payment.DeepLink, payment.QrCodeUrl
}
// Rejected by MoMo: payment.ProviderCode / payment.ProviderMessage say why.
```

Gateway rejections come back in the result. Network failures, timeouts and unreadable responses throw `PaymentGatewayException`.

### 3. Receive the IPN

Implement `IPaymentNotificationHandler` over your database, then map the endpoint:

```csharp
builder.Services.AddScoped<IPaymentNotificationHandler, OrderPayments>();
app.MapPaymentNotification("/payments/momo/ipn", "momo");

class OrderPayments(ShopDb db) : IPaymentNotificationHandler
{
    public async Task<PaymentOrder?> FindOrderAsync(string gateway, string orderId, CancellationToken ct) =>
        await db.Orders.Where(o => o.Id == orderId)
            .Select(o => new PaymentOrder(o.Amount, o.Status != OrderStatus.Pending))
            .SingleOrDefaultAsync(ct);

    // Called once per open order. Make the update conditional, because the same IPN can arrive twice at once.
    public Task HandleAsync(string gateway, CallbackVerificationResult n, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == n.OrderId && o.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, n.Status == PaymentStatus.Success ? OrderStatus.Paid : OrderStatus.Failed), ct);
}
```

The endpoint verifies the signature first, rejects unknown orders and amounts that differ from yours, acknowledges orders that are already completed without updating them again, and replies `204` as MoMo expects.

### 4. Return URL, query and refund

```csharp
// The customer's redirect is NOT proof of payment. Verify it, then ask MoMo:
var redirect = momo.VerifyCallback(PaymentCallbackReader.ReadQuery(request));
if (!redirect.IsValid)
{
    return Results.BadRequest();   // forged or incomplete link
}

var status = await momo.QueryAsync(new QueryPaymentRequest { OrderId = redirect.OrderId }, ct);   // Pending, Success, Failed, Cancelled, Refunded

var refund = await momo.RefundAsync(new RefundRequest
{
    OrderId = order.Id,
    TransactionId = order.MomoTransId,   // from the IPN (TransactionId)
    RefundId = "RF-" + order.Id,         // reuse the same id when retrying
    Amount = 20_000,                     // less than paid for a partial refund
}, ct);
```

## VNPay

```bash
dotnet user-secrets set "VietPayments:VnPay:TmnCode" "<tmn code>"
dotnet user-secrets set "VietPayments:VnPay:HashSecret" "<hash secret>"
```

```csharp
builder.Services.AddVnPay(o => builder.Configuration.GetSection("VietPayments:VnPay").Bind(o));
app.MapPaymentNotification("/payments/vnpay/ipn", "vnpay");   // GET, answers with RspCode JSON
```

The rest of the code is the same as for MoMo, with these differences:

- `CreatePaymentRequest.ClientIpAddress` is required. Creating a payment only builds a signed URL: VNPay reports a rejected request on its own page.
- The IPN URL is registered with VNPay, not sent with each payment. It must use HTTPS.
- Store `CreatePaymentResult.CreatedAt` with the order. Pass it back as `QueryPaymentRequest.CreatedAt` or `RefundRequest.PaymentCreatedAt`, and set `RefundRequest.PaymentAmount` when refunding.
- Some results are `Unknown` because the customer was charged but VNPay flagged or reversed the payment. Check those by hand. The IPN endpoint acknowledges them without calling your handler.
- Before going live, compare the production URLs in [docs/gateways/vnpay.md](docs/gateways/vnpay.md) with the ones VNPay sends you.

## Security notes

- **The return URL is not a source of truth.** The browser redirect after payment can be forged or never arrive. Only trust a callback/IPN whose signature has been verified, or the result of the gateway's query API.
- Always re-check the **amount** and **order id** of a callback against your own database. `MapPaymentNotification` does this through your `IPaymentNotificationHandler`.
- Callbacks/IPNs can be delivered more than once. Handle them idempotently: if an order is already paid, acknowledge and do not update it again.
- An IPN may never arrive (MoMo sent none for a cancelled payment in our sandbox test). Query orders that stay pending, both when the customer returns and on a schedule.
- Never commit gateway credentials. Use `dotnet user-secrets` or environment variables.

## Sample

[`samples/VietPayments.Sample.Web`](samples/VietPayments.Sample.Web) runs the whole flow with an in-memory order store, for each gateway that has credentials. Set the secrets above for that project and open a public tunnel to the app. Point `VietPayments:Momo:IpnUrl` at the tunnel for MoMo, or register the tunnel's IPN URL with VNPay, then:

```bash
dotnet run --project samples/VietPayments.Sample.Web
```

```bash
curl -X POST http://localhost:5000/orders -H "Content-Type: application/json" -d '{"amount":50000,"gateway":"vnpay"}'   # or "momo"
```

## Build and test

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"
```

Integration tests call the sandboxes. They skip themselves unless `VIETPAYMENTS_MOMO_PARTNER_CODE`, `VIETPAYMENTS_MOMO_ACCESS_KEY` and `VIETPAYMENTS_MOMO_SECRET_KEY` (MoMo) or `VIETPAYMENTS_VNPAY_TMN_CODE` and `VIETPAYMENTS_VNPAY_HASH_SECRET` (VNPay) are set:

```bash
dotnet test --filter-trait "Category=Integration"
```

## License

[MIT](LICENSE)
