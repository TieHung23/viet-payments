# MoMo: spec notes (API v2 gateway)

Internal notes for implementing `VietPayments.Momo`. This is a summary; it does not replace the official documentation.

## Sources and review date

| Source | Notes |
|--------|-------|
| developers.momo.vn (v3 docs) | On 2026-12-14 the site served a wrong TLS certificate (for `*.mservice.com.vn`) and returned 403, so it could not be read directly. Read from the Wayback Machine snapshot of **2026-08-08** of these pages: `payment/api/wallet/onetime`, `payment/api/result-handling/notification`, `payment/api/result-handling/resultcode`, `payment/api/payment-api/query`, `payment/api/payment-api/refund`, `payment/api/other/signature`, `payment/onboarding/test-instructions`. |
| [momo-wallet/java](https://github.com/momo-wallet/java) | Official Java SDK (updated 2024-10). Used to cross-check the create, query and refund signature strings and the endpoints. |
| [momo-wallet/payment](https://github.com/momo-wallet/payment) | Official samples in several languages. Used to cross-check the IPN/redirect signature string. |

> Once developers.momo.vn is reachable again, re-read the pages above to make sure nothing changed after 2026-08-08.

## Endpoints

| Environment | Base URL |
|-------------|----------|
| Sandbox | `https://test-payment.momo.vn/v2/gateway/api` |
| Production | `https://payment.momo.vn/v2/gateway/api` |

| API | Method + path |
|-----|---------------|
| Create payment | `POST /create` |
| Query status | `POST /query` |
| Refund | `POST /refund` |
| Refund query | `POST /refund/query` |

- Request and response bodies are JSON.
- The client timeout for API calls must be **at least 30 seconds**.

## Signing

- HMAC-SHA256, key is `secretKey`, data encoded as UTF-8, output is **lowercase** hex.
- The signature string is `key=value` pairs joined with `&`, keys sorted a→z from a **fixed list per API** (not every field in the body).
- Values go into the signature string raw, **without URL encoding**. Empty fields must still be present (for example `extraData=`, `description=`).
- `accessKey` is part of the signature string but is **not** sent in the body.

| API | Fields in the signature string (in order) |
|-----|-------------------------------------------|
| Create | `accessKey, amount, extraData, ipnUrl, orderId, orderInfo, partnerCode, redirectUrl, requestId, requestType` |
| Query | `accessKey, orderId, partnerCode, requestId` |
| Refund | `accessKey, amount, description, orderId, partnerCode, requestId, transId` |
| Refund query | `accessKey, orderId, partnerCode, requestId` |
| IPN and redirect | `accessKey, amount, extraData, message, orderId, orderInfo, orderType, partnerCode, payType, requestId, responseTime, resultCode, transId` |

**Response signatures:** the docs give a signature template for the create response, but the template has a typo (`payUrl=&payUrl`), the example response has no `signature`, and the Java SDK does not verify response signatures. Decision: verifying the signature of responses to outgoing API calls is **not required** (the channel is already HTTPS to MoMo).

## Create payment (`/create`, `requestType=captureWallet`)

Main request fields:

| Field | Type | Notes |
|-------|------|-------|
| `partnerCode` | string(50) | |
| `requestId` | string(50) | Unique per request; MoMo uses it for idempotency |
| `amount` | long | 1,000 – 50,000,000 VND |
| `orderId` | string(200) | Regex `^[0-9a-zA-Z]([-_.]*[0-9a-zA-Z]+)*$` |
| `orderInfo` | string(255) | |
| `redirectUrl` | string | WebLink or AppLink |
| `ipnUrl` | string | Path only; parameters must not contain special/Unicode characters or spaces |
| `requestType` | string | `captureWallet` |
| `extraData` | string(1000) | Base64 of JSON, defaults to `""` |
| `lang` | string | `vi` or `en` |
| `signature` | string | |

Optional: `subPartnerCode`, `storeName`, `storeId`, `orderGroupId`, `items` (up to 50), `deliveryInfo`, `userInfo`, `referenceId`, `autoCapture`.

Response: `partnerCode, requestId, orderId, amount, responseTime, message, resultCode, payUrl, deeplink, qrCodeUrl, deeplinkMiniApp, userFee`.
`qrCodeUrl` is the **data** to render a QR code yourself, not an image link. In production, `qrCodeUrl`, `deeplink` and `deeplinkMiniApp` require extra permission from MoMo.

## IPN and redirect

- IPN: MoMo sends a `POST` to `ipnUrl` with `Content-Type: application/json`.
- The merchant must reply with **HTTP 204** within **15 seconds**.
- Redirect: `GET redirectUrl?{params}`, with the same fields and the same signature string as the IPN. The redirect is **not** a source of truth.
- In the IPN JSON, `amount`, `transId`, `responseTime` and `resultCode` are **numbers**. The signature string must use their exact text form (no `.0`, no thousands separators).
- Fields **outside the signature string** must **not be trusted**: `partnerUserId`, `storeId`, `paymentOption`, `userFee`, `promotionInfo`.
- After the signature checks out, the application must still compare `partnerCode`, `orderId` and `amount` with its own database.

## Query (`/query`)

Request: `partnerCode, requestId, orderId, lang, signature`.
Response: `partnerCode, requestId, orderId, extraData, amount, transId, payType, resultCode, refundTrans, message, responseTime, paymentOption, promotionInfo`.

## Refund (`/refund`, `/refund/query`)

- Partial or full refunds.
- The refund's `orderId` is a **new** id and must differ from the original payment's `orderId`. The original transaction is identified by `transId`.
- `amount`: minimum 1,000 VND (10,000 VND for domestic ATM card payments); maximum 50,000,000 VND (30,000,000 VND for Tokenization).
- Request: `partnerCode, orderId, requestId, amount, transId, lang, description, transGroup?, signature`.
- Response: `partnerCode, orderId, requestId, amount, transId, resultCode, message, responseTime, transGroup?`.
- `/refund/query` takes the **refund's** `orderId` and returns `refundTrans` (refunds with `amount`, `resultCode`, `transId`, `createdTime`).
- `requestId` is the caller's refund id, so a retry gets the first result back. Codes `40`, `41`, `43`, `99` and unlisted codes do not prove that nothing was refunded, so they map to `Unknown`.
- `transGroup` is only for Buy Now Pay Later: not supported yet.

## resultCode and normalized status

Proposed mapping to `PaymentStatus` (always keep the original code in `ProviderCode`):

| resultCode | Meaning (summary) | `PaymentStatus` |
|------------|-------------------|-----------------|
| `0` | Successful | `Success` |
| `9000` | Authorized; the docs say to mark 1-step payments as successful | `Success` |
| `1000` | Initiated, waiting for user confirmation | `Pending` |
| `7000`, `7002` | Being processed | `Pending` |
| `1003` | Cancelled after being authorized | `Cancelled` |
| `1006` | User declined to confirm | `Cancelled` |
| `1017` | Cancelled by the merchant | `Cancelled` |
| `1001, 1002, 1004, 1005, 1007, 1026, 4001, 4002, 4100, 98, 99` | Failed (final) | `Failed` |
| Any other code | Unknown | `Unknown` |

Codes `10–47` (maintenance, bad format, merchant authentication failed, duplicated `requestId`/`orderId`, invalid amount...) are **request errors**, not transaction statuses. Codes `1080, 1081, 1088` are refund errors.

For final codes MoMo is idempotent on `requestId`: sending it again returns the same result. For non-final codes it answers `40` (duplicated `requestId`).

## Test vectors

The docs include example signatures for create, IPN, query, refund and refund query, but **do not publish the keys** used. All 3 sandbox key pairs published in MoMo's official GitHub repositories were tried: none reproduces the example signatures.

Alternative approach (recorded in CLAUDE.md):
1. Build the signature string from the docs' example inputs exactly; assert it matches the template in the table above character for character.
2. Compute the expected signature with an independent tool and a fixed fake key, for example:
   ```bash
   printf '%s' "$RAW" | openssl dgst -sha256 -hmac "$KEY" | awk '{print $2}'
   ```
3. Never use real sandbox keys or keys from MoMo's repositories as test keys.
