---
name: vietpayments
description: Add MoMo and VNPay payments to an ASP.NET Core project with the VietPayments NuGet packages. Creates a PaymentService, IPN and return endpoints, and an order store on the project's own database, so the user only has to add their keys. Use when the user wants Vietnamese payments, MoMo, VNPay, a payment link, an IPN handler or refunds in a .NET application.
---

# Add MoMo and VNPay payments

VietPayments is an unofficial library. MoMo and VNPay work today. ZaloPay does not yet: say so if the user asks for it.

At the end, the project builds and has a working `PaymentService`. The user adds their keys and the public address, and nothing else.

## Rules

- Never ask the user to paste keys into the chat, and never write keys into `appsettings.json` or any other file in the repository. Give the user the commands in step 6 to run themselves.
- Never change the signature, amount or status checks in the downloaded files to make something work.
- Take the amount from the order in the database, never from the browser.
- The return URL is not proof of payment. Only a verified IPN or the gateway's query API completes an order.

## 1. Look at the project

Find out:

- The target framework. It must be `net8.0` or later, and the project must be ASP.NET Core. Otherwise stop and tell the user.
- How orders are stored (EF Core, Dapper, something else) and which class is the order.
- How the project registers services, maps endpoints and names things.
- Whether it already has payment code. If it does, ask before replacing it.

If the user did not name a gateway, set up both. A gateway without keys stays off.

## 2. Install the packages

```bash
dotnet add package VietPayments.Momo --prerelease
dotnet add package VietPayments.VnPay --prerelease
dotnet add package VietPayments.AspNetCore --prerelease
```

## 3. Download the service

Use `curl`, so the code arrives unchanged. Run this in the web project's folder:

```bash
mkdir -p Payments
curl -fsSL https://tiehung23.github.io/viet-payments/example/PaymentService.cs -o Payments/PaymentService.cs
curl -fsSL https://tiehung23.github.io/viet-payments/example/PaymentSetup.cs -o Payments/PaymentSetup.cs
```

Read both files. Change the namespace to match the project, and keep the logic. They rely on implicit usings: if the project turned those off, add the missing `using` lines.

## 4. Write the order store

`IOrderStore` in `PaymentService.cs` is the only part to write. Implement it on the project's own database. For an EF Core example, download <https://tiehung23.github.io/viet-payments/example/solutions/EfOrderStore.cs>.

- The order needs these stored values: `Gateway`, `TransactionId`, `PaymentCreatedAt` and a payment status. Add the missing ones with a migration. Show the user the migration, and do not run it against a shared or production database.
- `Amount` is a whole number of VND (`long`). If the project uses `decimal`, reject amounts with a fraction instead of rounding them.
- `CompleteAsync` must be a single conditional update (`WHERE id = ... AND status = pending`). Reading the order and then saving it is wrong, because the same IPN can arrive twice at once.
- When an order becomes paid, other work often follows, such as sending an email or reducing stock. Do it only when that update changed one row.
- The order id goes to the gateway: letters, digits, `-`, `_` and `.`, at most 100 characters. Each payment needs its own id. If customers can retry a failed payment, store payment attempts and use the attempt's id.

If the project has no database yet, ask the user which one to use. Do not leave orders in memory.

## 5. Connect it

In `Program.cs`:

```csharp
builder.AddPayments();
builder.Services.AddScoped<IOrderStore, YourOrderStore>();
// after builder.Build():
app.MapPayments();
```

Then, in the project's own style:

- Call `PaymentService.CreateAsync(orderId, "momo" or "vnpay", clientIp, ct)` from the checkout, and redirect the customer to `PayUrl`. First check that the order belongs to the signed-in customer. Handle `IsSuccess == false`, `InvalidOperationException` and `PaymentGatewayException`.
- Replace the JSON answer of the return endpoint in `PaymentSetup.cs` with the project's result page. Show "waiting for confirmation" while the order is `Pending`.
- Call `PaymentService.RefreshAsync` regularly for orders that stay pending, because an IPN can get lost. Use the project's job runner if it has one. For an example, download <https://tiehung23.github.io/viet-payments/example/solutions/PendingPaymentsJob.cs>.
- Add a refund endpoint only if the user asks. It must be limited to staff, and it must store the refund id (at most 32 characters) before calling `RefundAsync`: after an exception or an `Unknown` result, retry with the same id.
- If the application runs behind a proxy, check that forwarded headers are configured, so the customer's IP address is right.
- If the application has antiforgery or a global login requirement, make sure `/payments/*/ipn` can still be called.

## 6. Check it, then hand over

1. Run `dotnet build`, and the project's tests.
2. Test the IPN without real keys. Start the application with these environment variables, on a test database: `VietPayments__PublicUrl=http://localhost:5000`, `VietPayments__VnPay__TmnCode=PRACTICE`, `VietPayments__VnPay__HashSecret=practice-secret`. Create an order with a `vnpay` payment. Download <https://tiehung23.github.io/viet-payments/example/send-ipn.sh> outside the project and run `HASH_SECRET=practice-secret URL=<your IPN address> bash send-ipn.sh <order id> <amount>`. Expect `RspCode` `00`, then `02` when you send it again. On a new order, expect `04` for a wrong amount.
3. Tell the user what you changed and what you could not test. Then give them these commands, for the gateways they use:

```bash
dotnet user-secrets init
dotnet user-secrets set "VietPayments:PublicUrl" "https://your-public-address"

dotnet user-secrets set "VietPayments:Momo:PartnerCode" "..."
dotnet user-secrets set "VietPayments:Momo:AccessKey" "..."
dotnet user-secrets set "VietPayments:Momo:SecretKey" "..."

dotnet user-secrets set "VietPayments:VnPay:TmnCode" "..."
dotnet user-secrets set "VietPayments:VnPay:HashSecret" "..."
```

Also tell them:

- `PublicUrl` must be reachable from the internet for IPNs to arrive. On a development machine, that needs a tunnel.
- VNPay needs the IPN address registered with them: `{PublicUrl}/payments/vnpay/ipn`, over HTTPS. MoMo receives it with each payment.
- The sandbox is the default. To go live, set the live keys and `VietPayments:Momo:Environment` or `VietPayments:VnPay:Environment` to `Production` on the server, as environment variables (`VietPayments__Momo__SecretKey`) or in a secret store.
- The library is an alpha version. VNPay's query and refund have not been confirmed against its live sandbox.
