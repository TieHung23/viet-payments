# CLAUDE.md

Guidance for Claude when working in this repository.

## Project overview

**VietPayments** is an (unofficial) set of .NET libraries for integrating Vietnamese payment gateways: **MoMo**, **ZaloPay**, **VNPay**. All gateways share one interface, so an application can switch or add gateways without rewriting its business code.

Goals:
- Create a payment link (PayUrl / QR / deeplink) with a single call.
- Sign and verify signatures **exactly right**. This is the core value of the library.
- Verify callbacks/IPNs safely and handle repeated deliveries.
- Support transaction status queries and refunds.
- Easy configuration through ASP.NET Core DI.

Implementation order: **MoMo → ZaloPay → VNPay**. VNPay already has community libraries, so it comes last.

> This is an **unofficial** library. Do not use logos or brand names in a way that makes users think it is an official SDK. The README must say "Unofficial".

## Language

- Everything in the repository is written in **English**: code, comments, XML docs, commit messages, PRs, `CLAUDE.md`, `docs/`, `CHANGELOG.md`.
- The only exception is the user guide, which has two versions: `README.md` (English) and `README.vi.md` (Vietnamese). Keep both in sync when either changes.

## Solution layout

```
VietPayments.sln
Directory.Build.props          # shared settings: TFMs, nullable, warnings, version
Directory.Packages.props       # Central Package Management
global.json                    # enables Microsoft.Testing.Platform for dotnet test
docs/gateways/                 # per-gateway spec notes (endpoints, signatures, sources)
docs/index.html                # GitHub Pages site: agent prompt, tutorial, practice
docs/skills/vietpayments/      # the skill AI agents download from the site
docs/example/                  # code the site shows and the skill installs; built and tested by CI
src/
  Directory.Build.props        # library-only settings: AOT, XML docs, package metadata
  VietPayments.Core/           # abstractions, shared models, signing/comparison helpers, errors
  VietPayments.Momo/
  VietPayments.ZaloPay/
  VietPayments.VnPay/
  VietPayments.AspNetCore/     # DI extensions, helpers to read callbacks from HttpRequest
tests/
  Directory.Build.props        # shared test settings and packages
  VietPayments.Core.Tests/
  VietPayments.Momo.Tests/
  VietPayments.ZaloPay.Tests/
  VietPayments.VnPay.Tests/
  VietPayments.AspNetCore.Tests/
  VietPayments.IntegrationTests/   # calls the real sandbox, runs only when env vars are set
samples/
  VietPayments.Sample.Web/     # ASP.NET Core minimal API demo of the full flow: create order → redirect → IPN
```

Each gateway is **its own NuGet package** and depends only on `VietPayments.Core`. The `Core` package must not depend on ASP.NET Core.

## Common commands

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"   # unit tests only, no network
dotnet test --filter-trait "Category=Integration"       # needs sandbox env vars
dotnet pack -c Release -o ./artifacts
dotnet format --verify-no-changes
```

## Technical conventions

- **Target**: `net8.0;net10.0` (the two LTS releases). Add `netstandard2.0` only when there is a real need, and then polyfill `CryptographicOperations.FixedTimeEquals`.
- Enable `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<IsAotCompatible>true</IsAotCompatible>`.
- **JSON**: only `System.Text.Json` with the source generator (`JsonSerializerContext`). No Newtonsoft, no reflection-based serialization.
- **HTTP**: typed clients through `IHttpClientFactory`. Never `new HttpClient()` yourself.
- **Async**: every I/O API is `async`, takes a `CancellationToken` as its last parameter, and uses `ConfigureAwait(false)` in library code.
- **Money**: use `long` (VND, no fractional part). Never `decimal`/`double` for amounts sent to a gateway. VNPay requires multiplying by 100 when sending; that happens inside the VNPay package, callers always pass the real amount.
- **Time**: handle the GMT+7 time zone explicitly, never depend on the server's time zone. Inject `TimeProvider` so it can be tested.
- **Configuration**: each gateway has an `XxxOptions` class, validated with `IValidateOptions<T>` at startup (ValidateOnStart). The `PaymentEnvironment { Sandbox, Production }` enum (Core) selects the endpoint.
- Public APIs must have XML doc comments.
- Do not add dependencies outside `Microsoft.Extensions.*` without discussing it first.

## Shared abstraction (Core)

```csharp
public interface IPaymentGateway
{
    string Name { get; }  // "momo", "zalopay", "vnpay"
    Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default);
    Task<PaymentStatusResult> QueryAsync(QueryPaymentRequest request, CancellationToken ct = default);
    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default);
    CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data);
}
```

- `CreatePaymentResult` contains `PayUrl`, `QrCodeUrl?`, `DeepLink?`, `RawResponse`.
- Status is normalized to the enum `PaymentStatus { Pending, Success, Failed, Cancelled, Refunded, Unknown }`. Always keep the gateway's original code in `ProviderCode` / `ProviderMessage`.
- Each gateway also exposes its own client (`IMomoClient`, ...) for gateway-specific features the shared interface does not cover.
- Errors: throw `PaymentGatewayException` (with `Gateway`, `ProviderCode`) for communication or configuration errors. Business outcomes such as a failed transaction are returned in the result, **never thrown**.

## Signing: rules per gateway

> ⚠️ The descriptions below are a guide. **Always check the latest official documentation** of each gateway before writing code, and update this file if anything differs. Every signing algorithm must have test vectors taken from the official documentation.

### MoMo (API v2, `/v2/gateway/api/*`)
> Details and sources: [docs/gateways/momo.md](docs/gateways/momo.md).
- HMAC-SHA256 with `secretKey`, output is a lowercase hex string.
- `rawSignature` is `key=value` pairs joined with `&`, **in the fixed alphabetical order defined for each API**, using raw values (no URL encoding):
  - Create (`/create`): `accessKey, amount, extraData, ipnUrl, orderId, orderInfo, partnerCode, redirectUrl, requestId, requestType`
  - Query (`/query`) and refund query (`/refund/query`): `accessKey, orderId, partnerCode, requestId`
  - Refund (`/refund`): `accessKey, amount, description, orderId, partnerCode, requestId, transId`
  - IPN and redirect: `accessKey, amount, extraData, message, orderId, orderInfo, orderType, partnerCode, payType, requestId, responseTime, resultCode, transId`
- `extraData` is base64-encoded JSON. It may be empty but must still appear in the signature string.
- The IPN is a JSON `POST`; reply with HTTP 204 within 15 seconds. IPN fields outside the signature string (`partnerUserId`, `storeId`, `paymentOption`, `userFee`, `promotionInfo`) must not be trusted.
- A refund uses a **new** `orderId`; the original transaction is identified by `transId`.
- Verifying the signature of responses to outgoing API calls is not required (the docs are inconsistent and the official SDK does not verify them either).

### ZaloPay (API v2)
- Create order: `mac = HMAC-SHA256(key1, "app_id|app_trans_id|app_user|amount|app_time|embed_data|item")`.
- `app_trans_id` has the form `yyMMdd_xxxx`, where the date is in GMT+7.
- Callback: the body is `{ data, mac, type }`; verify with `mac == HMAC-SHA256(key2, data)`. **key2 is only used for callbacks.**
- The callback reply is JSON `return_code` / `return_message` (see the docs for the meaning of each code: success, duplicate, ask to retry).

### VNPay (v2.1.0)
- Collect the `vnp_*` parameters, **sort keys ascending**, URL-encode values **exactly the way VNPay requires** (space becomes `+`), then sign with HMAC-SHA512 using `HashSecret`.
- When verifying a callback/IPN, remove `vnp_SecureHash` and `vnp_SecureHashType` before recomputing the signature.
- `vnp_Amount` = amount × 100. `vnp_CreateDate` / `vnp_ExpireDate` use the format `yyyyMMddHHmmss`, in GMT+7.
- The IPN reply is JSON `{ "RspCode": "...", "Message": "..." }` following the code table in the docs (success, order not found, order already confirmed, invalid amount, invalid signature...).

## Security rules (mandatory)

1. Compare signatures **only** with `CryptographicOperations.FixedTimeEquals`. Never `==` or `string.Equals`.
2. Callback/IPN: verify the signature **before** reading or trusting any other field.
3. IPN helpers must force the application to re-check the **amount** and **order id** against its own database. The library provides a hook for this and never lets it pass by default.
4. **Idempotency**: an IPN can be delivered many times. Docs and samples must show how to handle duplicates: if the order already succeeded, return the "already confirmed" code and do not update it again.
5. Never log `secretKey`, `key1`, `key2`, `HashSecret`, or full signatures. Log `orderId`, `requestId`, result codes. Log raw bodies only at Debug level, with sensitive fields masked.
6. The return URL (browser redirect) is **not** a source of truth for payment status. Only a signature-verified IPN/callback, or the query API, can be trusted. State this clearly in the README and the sample.
7. Never commit real sandbox credentials. Use `dotnet user-secrets` or environment variables. `.gitignore` must block `appsettings.*.local.json` and `.env`.

## Testing

- Framework: xUnit v3 on Microsoft.Testing.Platform (enabled in `global.json`), assertions with **Shouldly** (not FluentAssertions, whose v8 moved to a commercial license). Filters use the xUnit v3 syntax: `--filter-trait` / `--filter-not-trait`.
- **Test vectors**: for each gateway, take example requests and signatures from the official docs and assert that the generated signature matches character for character.
  - If the docs do not publish the key used for their example signatures (the MoMo case): use the docs' example inputs exactly, assert that the **signature string** matches the docs' template character for character, and get the expected signature from an independent tool (`openssl dgst -sha256 -hmac`) with a fixed fake key. Put the command used in a comment in the test.
  - Never use real sandbox keys or keys published in a gateway's repositories as test keys.
- Test negative cases too: wrong signature, missing field, wrong order, tampered amount, Vietnamese Unicode text with diacritics in `orderInfo`.
- Unit tests **never call the network**. Mock HTTP with a fake `HttpMessageHandler`.
- Integration tests carry `[Trait("Category", "Integration")]` and skip themselves (`Assert.SkipWhen`) when env vars are missing (`VIETPAYMENTS_MOMO_PARTNER_CODE`, ...).
- Use `FakeTimeProvider` for all logic involving time and transaction ids.

## Git and release rules

- `main` is the main branch. **Never push directly to `main`**: every change goes through a PR.
- Branch off `main` by change type: `feat/…`, `fix/…`, `test/…`, `docs/…`, `chore/…`, `ci/…`, `build/…` (for example `feat/momo-create-payment`).
- **Small commits, one logical change per commit.** Do not mix several features or several kinds of change (code + CI + docs) in one commit. A PR also holds a single feature.
- Commit messages and PR titles follow Conventional Commits (`feat(momo): ...`, `fix(vnpay): ...`, `test(zalopay): ...`, `ci: ...`).
- PRs into `main` run **CI** (`.github/workflows/ci.yml`): build, unit tests (Integration excluded), `dotnet format --verify-no-changes`. Merge only when CI is green. Use **squash merge**.
- **Claude merges its own PRs**: after opening a PR, Claude always waits for CI to finish and, when it is green, squash-merges it, deletes the branch and syncs local `main`, without asking. Claude never merges a red PR: it fixes the failure on the same branch and waits again.
- Merging into `main` runs **CD** (`.github/workflows/cd.yml`): build, test, pack, push to NuGet with `--skip-duplicate`.
- **Releasing a new version**: in the PR, bump `<Version>` in `Directory.Build.props` (SemVer, prereleases as `0.x.y-alpha.n`) and update `CHANGELOG.md`. Without a version bump, CD publishes nothing new.
- CD authenticates with NuGet **Trusted Publishing** (OIDC); there is no stored API key. The policy on nuget.org is tied to this repository, `cd.yml` and the `production` environment, so renaming any of them breaks publishing.
- The repository is **private** during development; make it public only when the owner asks.

## Working with Claude

- Before writing code for a new gateway, read its official documentation and summarize endpoints, fields and signature strings. If the docs differ from this file, report it.
- Order for each feature: models → signing function + test vectors → HTTP client → DI integration → sample.
- Every change must pass `dotnet build` and `dotnet test` with no warnings.
- Do not change the public API of `Core` once packages depend on it. If a change is needed, propose it first and record it in `CHANGELOG.md`.

## References

- MoMo: https://developers.momo.vn
- ZaloPay: https://docs.zalopay.vn
- VNPay: https://sandbox.vnpayment.vn/apis/docs/
- Libraries used as design references: payOS .NET (NuGet `payOS`), `VNPAY.NET`, `VNPay.NetCore`
