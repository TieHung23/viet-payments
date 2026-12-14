# VietPayments

**English** | [Tiếng Việt](README.vi.md)

> **Unofficial.** This project is not affiliated with, endorsed by, or supported by MoMo, ZaloPay, VNPay or any other payment provider. All trademarks belong to their respective owners.

.NET libraries for integrating Vietnamese payment gateways behind one shared interface, so an application can switch or add gateways without rewriting its business code.

**Status:** early development. No package is ready for production yet.

## Packages

| Package | Description |
|---------|-------------|
| `VietPayments.Core` | Shared abstractions (`IPaymentGateway`), models, signing helpers, errors |
| `VietPayments.Momo` | MoMo API v2 |
| `VietPayments.ZaloPay` | ZaloPay API v2 |
| `VietPayments.VnPay` | VNPay v2.1.0 |
| `VietPayments.AspNetCore` | Dependency injection and callback helpers for ASP.NET Core |

Targets `net8.0` and `net10.0`.

## Security notes

- **The return URL is not a source of truth.** The browser redirect after payment can be forged or never arrive. Only trust a callback/IPN whose signature has been verified, or the result of the gateway's query API.
- Always re-check the **amount** and **order id** of a callback against your own database.
- Callbacks/IPNs can be delivered more than once. Handle them idempotently: if an order is already paid, acknowledge and do not update it again.
- Never commit gateway credentials. Use `dotnet user-secrets` or environment variables.

## Build

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"
```

## License

[MIT](LICENSE)
